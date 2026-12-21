// 04e: la vida de los objetos dinámicos. Pruebas sin motor de las reglas del fork (Game/Objects) y la tabla de cuánto aguanta cada clase.
//   object-health          comprueba la escala (golpe x 10, la vida 1000 = los 100 de un peatón), que Take reproduce a cada regla y que el
//                          mismo golpe sobre el mismo estado da el mismo resultado (lo que viaja por red); y saca la tabla de golpes hasta
//                          el efecto por clase de object.dat (puño de Sandbox, puño y bate del juego, bala, choque de un coche de 1500 kg).
//   object-health "<carpeta del juego>" --tsv    además una línea por modelo (la carpeta primero: el segundo argumento es siempre la carpeta).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fork = Renderware;

public static partial class Program
{
	const int HitCap = 5000;

	static void ObjectHealth()
	{
		var fails = 0;
		void Check( bool ok, string what )
		{
			Console.WriteLine( $"  {(ok ? "bien" : "MAL ")}  {what}" );
			if ( !ok ) fails++;
		}

		var tsv = Environment.GetCommandLineArgs().Contains( "--tsv" );

		// ---- 1. la escala
		Console.WriteLine( "Escala del daño" );
		Check( Fork.DynamicObjectRules.InitialHealth == 1000f, "CObject::Init: la vida empieza en 1000" );
		Check( Fork.DynamicObjectRules.MeleeObjectDamageFactor == 10f, "FightHitObj: el daño de un golpe a un objeto es GetStrikeDamage x 10" );
		Check( Fork.DynamicObjectRules.GamePedHealth == Fork.DynamicObjectRules.SandboxPlayerHealth, "el peatón del juego (100) y el jugador de Sandbox (100) están en la misma escala" );
		Check( Fork.DynamicObjectRules.StrikeDamageFromSandbox( 12f ) == 12f, "puño o palanca de Sandbox (12) = golpe de 12 del juego" );
		Check( Fork.DynamicObjectRules.MeleeObjectDamage( 12f ) == 120f, "...que llega al objeto como 120" );

		// los 1000 de un objeto son los 100 de un peatón: con multiplicador 1, el mismo número de golpes, hasta que el golpe pasa 150 (o sea 15 x 10)
		var sameAsPed = true;
		for ( var s = 1; s <= 15; s++ )
			sameAsPed &= (int)MathF.Ceiling( Fork.DynamicObjectRules.GamePedHealth / s ) == Fork.DynamicObjectRules.HitsToDestroy( Fork.DynamicObjectRules.MeleeObjectDamage( s ), 1f );

		Check( sameAsPed, "con multiplicador 1 y golpes de 1 a 15, un objeto aguanta los mismos golpes que un peatón de 100 (1000 / (10 s) = 100 / s)" );
		Check( Fork.DynamicObjectRules.HitsToDestroy( Fork.DynamicObjectRules.MeleeObjectDamage( 18f ), 1f ) == 1, "un bate (18) pasa 150 (180) y lo destroza de una" );

		// ---- 2. los datos
		var map = new ForkMap();
		var names = new HashSet<string>( map.AllDefinitions.Select( d => d.Model ), StringComparer.OrdinalIgnoreCase );
		var dat = Fork.ObjectData.Read( new MemoryStream( File.ReadAllBytes( Path.Combine( Dir, "data/object.dat" ) ) ), Fork.GameVersion.SanAndreas, names.Contains );
		var models = dat.ModelIndex.Keys.OrderBy( m => m, StringComparer.OrdinalIgnoreCase ).ToList();
		Console.WriteLine( $"\nobject.dat: {models.Count} modelos con datos, {dat.Infos.Count} fichas distintas" );

		// ---- 3. cada regla por Take y a mano dan lo mismo, y el mismo golpe sobre el mismo estado da lo mismo
		int events = 0, takeDiff = 0, replayDiff = 0;
		var rng = new Random( 4 );
		foreach ( var model in models )
		{
			var info = dat.Get( model );
			for ( var combo = 0; combo < 4; combo++ )
			{
				bool breakable = (combo & 1) != 0, damaged = (combo & 2) != 0;
				var a = new Fork.DynamicObjectState( model, info, breakable, damaged, false ); // por las reglas sueltas
				var b = new Fork.DynamicObjectState( model, info, breakable, damaged, false ); // por Take
				var c = new Fork.DynamicObjectState( model, info, breakable, damaged, false ); // por Take, el mismo orden: "otra máquina"
				for ( var step = 0; step < 12; step++ )
				{
					var hit = RandomHit( rng );
					string ra, rb, rc;
					switch ( hit.Type )
					{
						case Fork.ObjectHitType.Collision:
						{
							var r = a.Collide( hit.Amount, hit.Kind );
							if ( !r.Destroyed && hit.Kind != Fork.ObjectHitKind.Ped && hit.Amount <= Fork.DynamicObjectRules.CollisionDamageThreshold && hit.Above ) r.Merge( a.RunOver() );
							ra = ForkHit( r );
							break;
						}
						case Fork.ObjectHitType.Bullet: ra = ForkHit( a.Shot( out var p1 ) ) + p1; break;
						case Fork.ObjectHitType.Strike: ra = ForkHit( a.Strike( hit.Amount, out var p2 ) ) + p2; break;
						default: ra = ForkHit( a.Blast( hit.VisibleDistance, hit.Amount ) ); break;
					}

					var tb = b.Take( hit, out var pushB );
					rb = ForkHit( tb ) + (hit.Type is Fork.ObjectHitType.Bullet or Fork.ObjectHitType.Strike ? pushB.ToString() : "");
					var tc = c.Take( hit, out var pushC );
					rc = ForkHit( tc ) + (hit.Type is Fork.ObjectHitType.Bullet or Fork.ObjectHitType.Strike ? pushC.ToString() : "");

					events++;
					if ( ra != rb || ForkState( a ) != ForkState( b ) ) takeDiff++;
					if ( rb != rc || ForkState( b ) != ForkState( c ) ) replayDiff++;
				}
			}
		}

		Console.WriteLine( $"\nTake contra las reglas sueltas y contra una réplica en otra máquina ({events} golpes)" );
		Check( takeDiff == 0, $"Take = Collide / Shot / Strike / Blast ({takeDiff} diferencias)" );
		Check( replayDiff == 0, $"el mismo golpe sobre el mismo estado da el mismo resultado ({replayDiff} diferencias)" );

		// ---- 4. el golpe del cuerpo a cuerpo
		Console.WriteLine( "\nGolpe cuerpo a cuerpo (FightHitObj)" );
		var strikeOk = true;
		foreach ( var model in models )
		{
			var info = dat.Get( model );
			var s = new Fork.DynamicObjectState( model, info, true, true, false );
			var before = s.Health;
			var r = s.Strike( 6f, out var push ); // el puño más flojo del juego
			var expected = MathF.Max( 0f, before - 60f * info.ColDamageMultiplier );
			if ( info.DamageEffect == Fork.ObjectDamageEffect.None && s.Health != expected ) strikeOk = false;
			if ( s.Health > before ) strikeOk = false;
			if ( push && info.UprootLimit > 0f && !r.Uprooted && s.IsStatic ) strikeOk = false; // empujar solo lo suelto
		}

		Check( strikeOk, "resta golpe x 10 x multiplicador de la vida, y no empuja lo que sigue clavado" );

		// una reja de madera, la vida a golpes
		var fence = models.FirstOrDefault( m => m.StartsWith( "DYN_F_R_WOOD", StringComparison.OrdinalIgnoreCase ) ) ?? models[0];
		var fenceInfo = dat.Get( fence );
		var fs = new Fork.DynamicObjectState( fence, fenceInfo, true, true, false );
		var count = 0;
		var logLine = $"  {fence} (multiplicador {fenceInfo.ColDamageMultiplier}, efecto {fenceInfo.DamageEffect}), puño de Sandbox (12):";
		while ( !fs.Removed && count < HitCap )
		{
			fs.Strike( 12f, out _ );
			count++;
		}

		Console.WriteLine( logLine + $" {count} golpes, vida {fs.Health}" );

		// ---- 5. la tabla por clase
		Console.WriteLine( "\nCuánto aguanta cada clase de objeto (golpes seguidos hasta que se aplica el efecto de daño; '-' = no lo recibe)" );
		Console.WriteLine( "  clase: efecto / disparo | modelos | puño Sandbox 12 | puño 6 del juego | bala | bate 18 | coche 1500 kg a 15 m/s | a 5 m/s" );
		var groups = new SortedDictionary<string, List<(string Model, int[] Hits)>>();
		var dump = new List<string>();
		foreach ( var model in models )
		{
			var info = dat.Get( model );
			var key = $"{info.DamageEffect} / {info.GunBreakMode}";
			var hits = new[]
			{
				HitsUntil( model, info, s => s.Strike( Fork.DynamicObjectRules.StrikeDamageFromSandbox( 12f ), out _ ) ),
				HitsUntil( model, info, s => s.Strike( 6f, out _ ) ),
				HitsUntil( model, info, s => s.Strike( 18f, out _ ) ),
				HitsUntil( model, info, s => s.Shot( out _ ) ),
				HitsUntil( model, info, s => s.Collide( Fork.DynamicObjectRules.HitIntensity( 1500f, Fork.GameUnits.SpeedToGame( 15f * 39.3701f ), false ), Fork.ObjectHitKind.Vehicle ) ),
				HitsUntil( model, info, s => s.Collide( Fork.DynamicObjectRules.HitIntensity( 1500f, Fork.GameUnits.SpeedToGame( 5f * 39.3701f ), false ), Fork.ObjectHitKind.Vehicle ) ),
			};

			if ( !groups.TryGetValue( key, out var list ) ) groups[key] = list = new();
			list.Add( (model, hits) );
			if ( tsv )
				dump.Add( $"{model}\t{info.DamageEffect}\t{info.GunBreakMode}\t{info.ColDamageMultiplier}\t{info.Mass}\t{info.UprootLimit}\t{string.Join( "\t", hits )}" );
		}

		foreach ( var (key, list) in groups )
		{
			string Col( int i )
			{
				var v = list.Select( x => x.Hits[i] ).Where( h => h > 0 ).OrderBy( h => h ).ToList();
				return v.Count == 0 ? "-" : v[0] == v[^1] ? v[0].ToString() : $"{v[0]}..{v[^1]} (mediana {v[v.Count / 2]})";
			}

			Console.WriteLine( $"  {key,-34} | {list.Count,4} | {Col( 0 ),-22} | {Col( 1 ),-22} | {Col( 3 ),-14} | {Col( 2 ),-10} | {Col( 4 ),-14} | {Col( 5 )}" );
		}

		// ejemplos con nombre
		Console.WriteLine( "\nEjemplos (golpes hasta el efecto: puño Sandbox / bala / coche a 15 m/s)" );
		foreach ( var m in new[] { "DYN_F_R_WOOD_1", "lamppost3", "CJ_BIN", "CJ_TRAFFIC_LIGHT3", "bar_barrier10", "trafficcone", "CJ_B_OPTIC1", "fire_hydrant", "CJ_FLAME_Drum_(F)" } )
		{
			var info = dat.Get( m );
			if ( info is null ) continue;
			var h = groups.Values.SelectMany( x => x ).First( x => string.Equals( x.Model, m, StringComparison.OrdinalIgnoreCase ) ).Hits;
			string F( int v ) => v > 0 ? v.ToString() : "-";
			Console.WriteLine( $"  {m,-20} mult {info.ColDamageMultiplier,4} efecto {info.DamageEffect,-17} {F( h[0] ),5} / {F( h[3] ),4} / {F( h[4] ),3}" );
		}

		if ( tsv )
		{
			Console.WriteLine( "\nmodelo\tefecto\tdisparo\tmultiplicador\tmasa\tuproot\tpuño12\tpuño6\tbate18\tbala\tcoche15\tcoche5" );
			foreach ( var l in dump ) Console.WriteLine( l );
		}

		Console.WriteLine( fails == 0 ? "\nobject-health: todo bien" : $"\nobject-health: {fails} comprobaciones MAL" );
		if ( fails != 0 ) Environment.ExitCode = 1;
	}

	/// <summary>Golpes seguidos hasta que se aplica el efecto de daño (<c>Destroyed</c>); 0 si no lo recibe en <see cref="HitCap"/>.</summary>
	static int HitsUntil( string model, Fork.ObjectInfo info, Func<Fork.DynamicObjectState, Fork.ObjectHitResult> hit )
	{
		var s = new Fork.DynamicObjectState( model, info, true, true, false );
		for ( var n = 1; n <= HitCap; n++ )
		{
			var r = hit( s );
			if ( r.Destroyed || r.Removed )
				return n;
		}

		return 0;
	}

	static Fork.ObjectHit RandomHit( Random rng )
	{
		var h = new Fork.ObjectHit
		{
			Type = (Fork.ObjectHitType)rng.Next( 4 ),
			Point = new Vector3( rng.Next( 100 ), rng.Next( 100 ), rng.Next( 100 ) ),
			Direction = Vector3.Forward,
		};

		switch ( h.Type )
		{
			case Fork.ObjectHitType.Collision:
				h.Kind = (Fork.ObjectHitKind)rng.Next( 3 );
				h.Amount = new[] { 5f, 21f, 120f, 600f, 4000f, 30000f }[rng.Next( 6 )];
				h.Above = rng.Next( 2 ) == 0;
				break;
			case Fork.ObjectHitType.Strike: h.Amount = new[] { 6f, 9f, 12f, 15f, 18f, 25f, 200f }[rng.Next( 7 )]; break;
			case Fork.ObjectHitType.Explosion:
				h.Amount = new[] { 0.05f, 0.3f, 1f }[rng.Next( 3 )];
				h.VisibleDistance = new[] { 20f, 300f, 2000f }[rng.Next( 3 )];
				break;
		}

		return h;
	}
}
