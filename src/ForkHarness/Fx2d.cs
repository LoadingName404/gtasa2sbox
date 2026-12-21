// 03f (PR 7): luces 2DFX y coronas del fork contra las nuestras.
//   fx2d-census [carpeta] [--hora h] [--tsv f]   la salida de GtaSaTool fx2d-census, leyendo los DFF con el lector del fork y
//                                                evaluando Light2dLogic del fork (mismas líneas, mismas cifras)
//   fx2d                                         (dentro de "all"/"fx2d") compara Light2dLogic y CoronaPool de las dos implementaciones
//                                                entrada por entrada sobre las luces reales de toda la instalación

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ours = GtaSa.Formats;
using Fork = Renderware;
using static Renderware.Light2dFlags;
using static GtaSa.Formats.World.Light2dFlags;

public static partial class Program
{
	/// <summary><c>GetDayNightBalance</c> (igual que <c>WorldLighting.DayNightBalance</c> del fork, que es de Resource).</summary>
	static float DayNightBalance( float m )
	{
		if ( m < 360f ) return 1f;
		if ( m < 420f ) return (420f - m) / 60f;
		if ( m < 1200f ) return 0f;
		if ( m >= 1260f ) return 1f;
		return 1f - (1260f - m) / 60f;
	}

	static string FlagText( Fork.LightEffect l ) =>
		$"{(l.AtDay() ? "día " : "")}{(l.AtNight() ? "noche " : "")}{(l.CheckObstacles() ? "LOS " : "")}{(l.CheckDirection() ? "dir " : "")}{(l.OnlyLongDistance() ? "neón " : "")}{(l.Blinking1() ? "b1 " : "")}{(l.Blinking2() ? "b2 " : "")}{(l.Blinking3() ? "b3 " : "")}".Trim();

	static int Fx2dCensus( string[] a )
	{
		var tsv = Opt( a, "--tsv" );
		RequireExtracted( tsv );
		var hour = float.Parse( Opt( a, "--hora" ) ?? "22", CultureInfo.InvariantCulture );
		var flash = new SortedDictionary<int, int>();
		var textures = new SortedDictionary<string, int>();
		var flags = new SortedDictionary<string, int>();
		var states = new SortedDictionary<string, int>();
		int files = 0, withLights = 0, lights = 0, errors = 0, pointLights = 0, noCorona = 0, nonObjectLights = 0;
		float maxSize = 0, maxRange = 0, maxFar = 0;
		var rows = tsv != null ? new List<string> { "modelo\ti\tcolor\tfar\tpunto\ttam\tdestello\tflags\ttextura\tpos" } : null;
		var rng = new Random( 1 );
		var dayNight = DayNightBalance( hour * 60f );

		foreach ( var (label, data) in All( ".dff", "models" ) )
		{
			files++;
			Fork.DffFile dff;
			try { dff = new Fork.DffFile( new MemoryStream( data ) ); }
			catch ( Exception e ) when ( e is InvalidDataException or ArgumentException or IndexOutOfRangeException ) { errors++; continue; }

			var all = dff.GeometryList.Geometries.Where( g => g is not null ).SelectMany( g => g.Effects2D ).Count( f => f.Type == Fork.Effect2DType.Light );
			var fx = dff.ObjectEffects().ToList();
			var n = 0;
			for ( var i = 0; i < fx.Count; i++ )
			{
				if ( fx[i].Type != Fork.Effect2DType.Light || fx[i].Light is null ) continue;
				var l = fx[i].Light.Value;
				n++;
				lights++;
				flash[l.LightType] = flash.GetValueOrDefault( l.LightType ) + 1;
				textures[l.Corona] = textures.GetValueOrDefault( l.Corona ) + 1;
				var fl = FlagText( l );
				flags[fl] = flags.GetValueOrDefault( fl ) + 1;
				if ( l.Range != 0 ) pointLights++;
				if ( l.WithoutCorona() ) noCorona++;
				maxSize = MathF.Max( maxSize, l.Size ); maxRange = MathF.Max( maxRange, l.Range ); maxFar = MathF.Max( maxFar, l.Distance );
				var st = Fork.Light2dLogic.Process( l, i, 1234, 100000, 1000, dayNight, 0f, 0f, 0f, 0f, 1f, 10f, rng );
				var key = st.On ? "prendida" : st.OffVersion ? "apagada (versión off)" : st.UpdateCoords ? "solo posición" : "nada";
				states[key] = states.GetValueOrDefault( key ) + 1;
				// el fork no guarda el alfa del color (03c): se escribe 255
				var p = fx[i].Position;
				rows?.Add( string.Join( '\t', label, i, $"{l.Color.r},{l.Color.g},{l.Color.b},{l.Color.a}", l.Distance.ToString( CultureInfo.InvariantCulture ), l.Range.ToString( CultureInfo.InvariantCulture ),
					l.Size.ToString( CultureInfo.InvariantCulture ), l.LightType, fl, l.Corona, $"({p.x:0.####}, {p.y:0.####}, {p.z:0.####})" ) );
			}
			if ( n > 0 ) withLights++;
			nonObjectLights += all - n;
		}
		Console.WriteLine( $"{files} DFF ({errors} errores), {withLights} con luces en el modelo de objeto, {lights} luces ({nonObjectLights} en otras geometrías, que el juego no usa) (lector y lógica del fork)" );
		Console.WriteLine( $"luces con luz puntual: {pointLights}; sin corona: {noCorona}; tamaño máx. {maxSize:0.##} m, luz puntual máx. {maxRange:0.#} m, distancia de corona máx. {maxFar:0.#} m" );
		Console.WriteLine( "destello (e2dCoronaFlashType): " + string.Join( ", ", flash.Select( kv => $"{(Fork.CoronaFlashType)kv.Key}={kv.Value}" ) ) );
		Console.WriteLine( "texturas de corona: " + string.Join( ", ", textures.Select( kv => $"{kv.Key}={kv.Value}" ) ) );
		Console.WriteLine( "banderas:" );
		foreach ( var kv in flags.OrderByDescending( k => k.Value ).Take( 15 ) ) Console.WriteLine( $"  {kv.Value,6}  {kv.Key}" );
		Console.WriteLine( $"a las {hour:0.#} h (balance día/noche {dayNight:0.00}), evaluando una vez: " + string.Join( ", ", states.Select( kv => $"{kv.Key}={kv.Value}" ) ) );
		if ( tsv != null ) { System.IO.Directory.CreateDirectory( Path.GetDirectoryName( Path.GetFullPath( tsv ) ) ); File.WriteAllLines( tsv, rows ); Console.WriteLine( $" {tsv}" ); }
		return errors == 0 ? 0 : 1;
	}

	/// <summary>
	/// La lógica de luces y el pool de coronas del fork contra los nuestros, con las mismas luces (las de todos los DFF leídos con
	/// cada lector) y entradas variadas: horas, climas, tiempos, semillas, direcciones.
	/// </summary>
	static void Fx2d()
	{
		var t = new Tally();
		long evaluated = 0, different = 0;
		var rngA = new Random( 7 );
		var rngB = new Random( 7 );
		foreach ( var (label, data) in All( ".dff", "models" ) )
		{
			Ours.Dff.DffFile ours;
			Fork.DffFile fork;
			try
			{
				ours = Ours.Dff.DffFile.Parse( data );
				fork = new Fork.DffFile( new MemoryStream( data ) );
			}
			catch ( Exception ) { continue; }

			var fa = ours.ObjectEffects();
			var fb = fork.ObjectEffects().ToList();
			if ( fa.Count != fb.Count ) { t.Add( "DFF con distinto número de 2DFX en el atómico de objeto", label ); continue; }

			for ( var i = 0; i < fa.Count; i++ )
			{
				if ( fa[i].Type != Ours.Dff.Dff2dEffectType.Light || fa[i].Light is null ) continue;
				var la = fa[i].Light;
				var lb = fb[i].Light.Value;
				var sameData = la.CoronaFlashType == lb.LightType && la.Flags == lb.Flags && la.CoronaSize == lb.Size && la.CoronaFarClip == lb.Distance && la.PointLightRange == lb.Range
					&& la.Color.R == lb.Color.r && la.Color.G == lb.Color.g && la.Color.B == lb.Color.b && (la.CoronaTexture ?? "") == (lb.Corona ?? "");
				t.Add( sameData ? "luz: datos iguales (destello, flags, tamaño, distancia, luz puntual, color RGB, textura)" : "luz: datos distintos", sameData ? null : $"{label} #{i}" );
				if ( la.CheckDirection() && (la.OffsetX != (int)lb.Offset.x || la.OffsetY != (int)lb.Offset.y || la.OffsetZ != (int)lb.Offset.z) )
					t.Add( "luz con dirección: desfase distinto", $"{label} #{i}" );

				// los flags se leen igual con los dos juegos de métodos
				var sameFlags = la.CheckObstacles() == lb.CheckObstacles() && la.WithoutCorona() == lb.WithoutCorona() && la.OnlyLongDistance() == lb.OnlyLongDistance() && la.AtDay() == lb.AtDay()
					&& la.AtNight() == lb.AtNight() && la.Blinking1() == lb.Blinking1() && la.Blinking2() == lb.Blinking2() && la.Blinking3() == lb.Blinking3() && la.OnlyFromBelow() == lb.OnlyFromBelow()
					&& la.CheckDirection() == lb.CheckDirection() && la.FogType() == lb.FogType() && la.UpdateHeightAboveGround() == lb.UpdateHeightAboveGround();
				t.Add( sameFlags ? "luz: bits de flags iguales" : "luz: bits de flags distintos", sameFlags ? null : $"{label} #{i}" );

				// Process con entradas variadas
				for ( var k = 0; k < 24; k++ )
				{
					var seed = (uint)rngA.Next();
					rngB.Next();
					var timeMs = (uint)rngA.Next(); rngB.Next();
					var frame = (uint)rngA.Next( 100000 ); rngB.Next();
					var balance = k % 4 == 0 ? 0f : k % 4 == 1 ? 1f : (float)rngA.NextDouble(); if ( k % 4 > 1 ) rngB.NextDouble();
					var wet = k % 3 == 0 ? 1f : 0f;
					var rain = k % 5 == 0 ? 0.6f : 0f;
					var x = (float)(rngA.NextDouble() * 6000 - 3000); rngB.NextDouble();
					var y = (float)(rngA.NextDouble() * 6000 - 3000); rngB.NextDouble();
					var dot = k % 2 == 0 ? 1f : -1f;
					var sa = Ours.World.Light2dLogic.Process( la, i, seed, timeMs, frame, balance, wet, rain, x, y, dot, 10f - k * 0.2f, new Random( k ) );
					var sb = Fork.Light2dLogic.Process( lb, i, seed, timeMs, frame, balance, wet, rain, x, y, dot, 10f - k * 0.2f, new Random( k ) );
					evaluated++;
					var same = sa.On == sb.On && sa.OffVersion == sb.OffVersion && sa.UpdateCoords == sb.UpdateCoords && sa.R == sb.R && sa.G == sb.G && sa.B == sb.B && sa.Alpha == sb.Alpha
						&& sa.Size == sb.Size && sa.TimeFade == sb.TimeFade && sa.LightFade == sb.LightFade;
					if ( !same ) { different++; t.Add( "Light2dLogic.Process distinto", $"{label} #{i} k={k}" ); }
				}
			}
		}
		t.Add( "Light2dLogic.Process evaluadas (luces reales × 24 entradas)", null, (int)evaluated );
		t.Add( "Light2dLogic.Process distintas", null, (int)different );

		// el pool de coronas: la misma secuencia de registros y cuadros en los dos
		var pa = new Ours.World.CoronaPool();
		var pb = new Fork.CoronaPool();
		var r = new Random( 3 );
		long poolDiff = 0, steps = 0;
		for ( var frame = 0; frame < 3000; frame++ )
		{
			var cam = (x: (float)(r.NextDouble() * 100), y: (float)(r.NextDouble() * 100), z: 5f);
			for ( var k = 0; k < 40; k++ )
			{
				var id = (uint)(1 + r.Next( 90 ));
				var pos = (x: (float)(r.NextDouble() * 400 - 150), y: (float)(r.NextDouble() * 400 - 150), z: (float)(r.NextDouble() * 20));
				var inten = (byte)r.Next( 256 );
				var range = 50f + r.Next( 300 );
				var neon = r.Next( 4 ) == 0;
				var below = r.Next( 6 ) == 0;
				var los = r.Next( 3 ) == 0;
				var mode = r.Next( 3 );
				var bright = r.Next( 5 ) == 0;
				pa.Register( id, 10, 20, 30, inten, new Ours.Dff.RwV3( pos.x, pos.y, pos.z ), 1f, range, "coronastar", los, neon, 0.8f, bright, 15f, below, new Ours.Dff.RwV3( cam.x, cam.y, cam.z ) );
				pb.Register( id, 10, 20, 30, inten, new Vector3( pos.x, pos.y, pos.z ), 1f, range, "coronastar", los, neon, 0.8f, bright, 15f, below, new Vector3( cam.x, cam.y, cam.z ) );
				if ( mode == 0 ) { pa.UpdateCoords( id, new Ours.Dff.RwV3( pos.x + 1, pos.y, pos.z ), range, new Ours.Dff.RwV3( cam.x, cam.y, cam.z ) ); pb.UpdateCoords( id, new Vector3( pos.x + 1, pos.y, pos.z ), range, new Vector3( cam.x, cam.y, cam.z ) ); }
			}
			var seed = frame;
			bool Los( float x, float y, float z ) => ((int)(x * 7 + y * 13 + z) + seed) % 3 != 0;
			// la prueba de visibilidad y el "fuera de pantalla" salen de una función de la posición: igual en los dos
			foreach ( var c in pa.Coronas ) c.OffScreen = c.Id % 5 == frame % 5;
			foreach ( var c in pb.Coronas ) c.OffScreen = c.Id % 5 == frame % 5;
			pa.Update( 1f, new Ours.Dff.RwV3( cam.x, cam.y, cam.z ), ( c, _ ) => Los( c.X, c.Y, c.Z ) );
			pb.Update( 1f, new Vector3( cam.x, cam.y, cam.z ), ( c, _ ) => Los( c.x, c.y, c.z ) );
			steps++;
			var same = pa.Count == pb.Count && pa.Dropped == pb.Dropped;
			for ( var i = 0; same && i < Ours.World.CoronaPool.MaxCoronas; i++ )
			{
				var x = pa.Coronas[i];
				var y = pb.Coronas[i];
				same = x.Id == y.Id && x.A == y.A && x.FadedIntensity == y.FadedIntensity && x.R == y.R && x.Size == y.Size && x.FarClip == y.FarClip && x.NearClip == y.NearClip;
				if ( same && x.Id != 0 ) same = Ours.World.CoronaPool.Intensity( x, 40f ) == Fork.CoronaPool.Intensity( y, 40f );
			}
			if ( !same ) poolDiff++;
		}
		t.Add( "CoronaPool: cuadros comparados (40 registros por cuadro, 64 coronas)", null, (int)steps );
		t.Add( "CoronaPool: cuadros distintos", null, (int)poolDiff );
		t.Print();
	}
}
