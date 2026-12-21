// 03f (PR 10): las reglas de los objetos dinámicos y rompibles del fork contra las nuestras.
//   objects-port    compara DynamicObjectRules / DynamicObjectState / BreakPieceBuilder del fork (Game/Objects) con los de gtasa2sbox:
//                   las funciones sueltas sobre una rejilla de valores, el estado de cada modelo de object.dat tras secuencias de golpes
//                   (choques, balas, cuerpo a cuerpo, explosiones, atropello) y los grupos de pedazos de los 264 Breakable PLG

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	static void ObjectsPort()
	{
		var t = new Tally();
		ObjectRulesPort( t );
		ObjectStatesPort( t );
		BreakGroupsPort( t );
		t.Print();
	}

	static bool SameVec( Ours.Dff.RwV3 a, Vector3 b ) => Close( a.X, b.x, 1e-6f ) && Close( a.Y, b.y, 1e-6f ) && Close( a.Z, b.z, 1e-6f );

	// ------------------------------------------------------------ funciones sueltas

	static void ObjectRulesPort( Tally t )
	{
		var names = new[] { "samsite", "SAMSITE2", "fire_hydrant", "", "bar_barrier10", "CJ_BIN" };
		var ok = names.All( n => Ours.World.DynamicObjectRules.DummyDistanceFor( n ) == Fork.DynamicObjectRules.DummyDistanceFor( n ) );
		t.Add( ok ? "DummyDistanceFor: igual" : "DummyDistanceFor: distinto" );

		var rng = new Random( 11 );
		bool revert = true, strength = true, impulse = true, damping = true, intensity = true;
		for ( var k = 0; k < 20000; k++ )
		{
			float R() => (float)(rng.NextDouble() * 2000 - 1000);
			var model = k % 5 == 0 ? "samsite" : "cj_bin";
			var o = new Vector3( R(), R(), R() );
			var d = new Vector3( R(), R(), R() );
			var c = new Vector3( R(), R(), R() );
			revert &= Ours.World.DynamicObjectRules.ShouldRevertToDummy( model, new Ours.Dff.RwV3( o.x, o.y, o.z ), new Ours.Dff.RwV3( d.x, d.y, d.z ), new Ours.Dff.RwV3( c.x, c.y, c.z ) )
				== Fork.DynamicObjectRules.ShouldRevertToDummy( model, o, d, c );

			var dist = (float)(rng.NextDouble() * 20);
			var radius = (float)(rng.NextDouble() * 15);
			strength &= Ours.World.DynamicObjectRules.BlastStrength( dist, radius ) == Fork.DynamicObjectRules.BlastStrength( dist, radius );

			var mass = (float)(rng.NextDouble() * 3000);
			var s = (float)rng.NextDouble();
			impulse &= Ours.World.DynamicObjectRules.BlastImpulse( mass, s, dist * 30 ) == Fork.DynamicObjectRules.BlastImpulse( mass, s, dist * 30 );

			var air = (float)(rng.NextDouble() * 1.2 - 0.05);
			damping &= Close( Ours.World.DynamicObjectRules.DampingPerSecond( air ), Fork.DynamicObjectRules.DampingPerSecond( air ), 1e-6f );

			var speed = (float)(rng.NextDouble() * 2);
			var elast = (float)rng.NextDouble();
			intensity &= Ours.World.DynamicObjectRules.HitIntensity( mass, speed, k % 2 == 0, elast ) == Fork.DynamicObjectRules.HitIntensity( mass, speed, k % 2 == 0, elast );
		}

		t.Add( revert ? "ShouldRevertToDummy (20 000): igual" : "ShouldRevertToDummy: distinto" );
		t.Add( strength ? "BlastStrength (20 000): igual" : "BlastStrength: distinto" );
		t.Add( impulse ? "BlastImpulse (20 000): igual" : "BlastImpulse: distinto" );
		t.Add( damping ? "DampingPerSecond (20 000): igual" : "DampingPerSecond: distinto" );
		t.Add( intensity ? "HitIntensity (20 000): igual" : "HitIntensity: distinto" );
	}

	// ------------------------------------------------------------ estado tras golpes

	static Ours.World.ObjectHitKind OursKind( int k ) => (Ours.World.ObjectHitKind)k;
	static Fork.ObjectHitKind ForkKind( int k ) => (Fork.ObjectHitKind)k;

	static string OursHit( Ours.World.ObjectHitResult r ) =>
		$"{(r.Uprooted ? 'U' : '-')}{(r.Destroyed ? 'D' : '-')}{(r.ModelChanged ? 'M' : '-')}{(r.Removed ? 'R' : '-')}{(r.Break ? 'B' : '-')}{(r.BreakJustFaces ? 'F' : '-')}" +
		$"{(r.Explode ? 'X' : '-')}{(r.PlayFx ? 'P' : '-')}{(r.FxAtHitPoint ? 'H' : '-')}{(r.HydrantWater ? 'W' : '-')}{(r.BlastPush ? 'S' : '-')}{(r.ExplodeLaunch ? 'L' : '-')}";

	static string ForkHit( Fork.ObjectHitResult r ) =>
		$"{(r.Uprooted ? 'U' : '-')}{(r.Destroyed ? 'D' : '-')}{(r.ModelChanged ? 'M' : '-')}{(r.Removed ? 'R' : '-')}{(r.Break ? 'B' : '-')}{(r.BreakJustFaces ? 'F' : '-')}" +
		$"{(r.Explode ? 'X' : '-')}{(r.PlayFx ? 'P' : '-')}{(r.FxAtHitPoint ? 'H' : '-')}{(r.HydrantWater ? 'W' : '-')}{(r.BlastPush ? 'S' : '-')}{(r.ExplodeLaunch ? 'L' : '-')}";

	static string OursState( Ours.World.DynamicObjectState s ) =>
		$"{s.Health:R}|{s.IsStatic}|{s.RenderDamaged}|{s.Removed}|{s.IsBroken}|{s.IsExploded}";

	static string ForkState( Fork.DynamicObjectState s ) =>
		$"{s.Health:R}|{s.IsStatic}|{s.RenderDamaged}|{s.Removed}|{s.IsBroken}|{s.IsExploded}";

	static void ObjectStatesPort( Tally t )
	{
		var map = new ForkMap();
		var modelNames = new HashSet<string>( map.AllDefinitions.Select( d => d.Model ), StringComparer.OrdinalIgnoreCase );
		var bytes = File.ReadAllBytes( Path.Combine( Dir, "data/object.dat" ) );
		var oursDat = Ours.Data.ObjectDatFile.Parse( bytes, modelNames.Contains );
		var forkDat = Fork.ObjectData.Read( new MemoryStream( bytes ), Fork.GameVersion.SanAndreas, modelNames.Contains );

		var models = oursDat.ModelIndex.Keys.OrderBy( m => m, StringComparer.OrdinalIgnoreCase ).ToList();
		t.Add( "modelos con datos (nuestro / fork)", null, models.Count );
		t.Add( models.Count == forkDat.ModelIndex.Count ? "modelos de object.dat: mismo número" : "modelos de object.dat: distinto número" );

		int states = 0, events = 0, diffs = 0;
		var kinds = new[] { 0, 1, 2 };
		var intensities = new[] { 5f, 21f, 120f, 600f, 4000f, 30000f };
		foreach ( var model in models )
		{
			var oi = oursDat.Get( model );
			var fi = forkDat.Get( model );
			if ( fi is null ) { diffs++; t.Add( "modelo sin datos en el fork", model ); continue; }

			for ( var combo = 0; combo < 8; combo++ )
			{
				bool breakable = (combo & 1) != 0, damaged = (combo & 2) != 0, glass = (combo & 4) != 0;
				var os = new Ours.World.DynamicObjectState( model, oi, breakable, damaged, glass );
				var fs = new Fork.DynamicObjectState( model, fi, breakable, damaged, glass );
				states++;
				var rng = new Random( HashCode.Combine( model.ToLowerInvariant().GetHashCode(), combo ) & 0x7fffffff );
				for ( var step = 0; step < 14 && diffs < 20; step++ )
				{
					string a, b;
					var pick = rng.Next( 8 );
					switch ( pick )
					{
						case 0:
						case 1:
						case 2:
						{
							var kind = kinds[rng.Next( kinds.Length )];
							var inten = intensities[rng.Next( intensities.Length )];
							a = OursHit( os.Collide( inten, OursKind( kind ) ) );
							b = ForkHit( fs.Collide( inten, ForkKind( kind ) ) );
							break;
						}
						case 3:
						{
							a = OursHit( os.Shot( out var pa ) ) + pa;
							b = ForkHit( fs.Shot( out var pb ) ) + pb;
							break;
						}
						case 4: a = OursHit( os.RunOver() ); b = ForkHit( fs.RunOver() ); break;
						case 5:
						{
							var dmg = new[] { 5f, 20f, 80f, 200f, 1200f }[rng.Next( 5 )];
							a = OursHit( os.Melee( dmg ) ); b = ForkHit( fs.Melee( dmg ) );
							break;
						}
						case 6:
						{
							var strength = new[] { 0.05f, 0.3f, 1f }[rng.Next( 3 )];
							var visible = new[] { 20f, 300f, 2000f }[rng.Next( 3 )];
							a = OursHit( os.Blast( visible, strength ) ); b = ForkHit( fs.Blast( visible, strength ) );
							break;
						}
						default: os.Reset(); fs.Reset(); a = b = "reset"; break;
					}

					events++;
					var sa = OursState( os );
					var sb = ForkState( fs );
					if ( a != b || sa != sb )
					{
						diffs++;
						t.Add( "evento distinto", $"{model} combo {combo} paso {step} pick {pick}: {a} {sa} / {b} {sb}" );
					}

					// ya no queda nada que probar: un rompible roto no vuelve a golpearse hasta el reset
				}
			}
		}

		t.Add( "estados probados", null, states );
		t.Add( "eventos comparados", null, events );
		t.Add( diffs == 0 ? "DynamicObjectState: igual" : "DynamicObjectState: distinto", null );
	}

	// ------------------------------------------------------------ pedazos de los rompibles

	static void BreakGroupsPort( Tally t )
	{
		var names = new SortedDictionary<string, Ours.Img.ImgArchive>( StringComparer.OrdinalIgnoreCase );
		var open = new List<Ours.Img.ImgArchive>();
		foreach ( var rel in new[] { "models/gta3.img", "models/gta_int.img" } )
		{
			var img = new Ours.Img.ImgArchive( File.OpenRead( Path.Combine( Dir, rel ) ) );
			open.Add( img );
			foreach ( var e in img.Entries )
				if ( e.Name.EndsWith( ".dff", StringComparison.OrdinalIgnoreCase ) && !names.ContainsKey( e.Name ) ) names[e.Name] = img;
		}

		int geoms = 0, groupsTotal = 0, diffs = 0, trianglesTotal = 0;
		var velocities = new[] { (new Vector3( 0f, 0f, 0f ), 0f), (new Vector3( 0.01f, -0.02f, 0.05f ), 0.03f), (new Vector3( 0.2f, 0.1f, 0.3f ), 0.1f) };
		foreach ( var (name, img) in names )
		{
			Fork.DffFile forkDff;
			Ours.Dff.DffFile oursDff;
			try
			{
				var data = img.Read( name );
				forkDff = new Fork.DffFile( new MemoryStream( data, false ) );
				oursDff = Ours.Dff.DffFile.Parse( data );
			}
			catch ( Exception ) { continue; }

			var fg = forkDff.GeometryList.Geometries;
			for ( var gi = 0; gi < fg.Length && gi < oursDff.Geometries.Count; gi++ )
			{
				var fb = fg[gi]?.Breakable;
				var ob = oursDff.Geometries[gi].ReadBreakable();
				if ( fb is null != ob is null ) { diffs++; t.Add( "Breakable distinto (uno lo tiene)", name ); continue; }
				if ( fb is null ) continue;
				geoms++;

				foreach ( var justFaces in new[] { false, true } )
				{
					foreach ( var (v, rand) in velocities )
					{
						var seed = HashCode.Combine( name.ToLowerInvariant().GetHashCode(), gi, justFaces ) & 0x7fffffff;
						var og = Ours.World.BreakPieces.Build( ob, justFaces, new Ours.Dff.RwV3( v.x, v.y, v.z ), rand, new Random( seed ) );
						var fgs = Fork.BreakPieceBuilder.Build( fb, justFaces, v, rand, new Random( seed ) );
						groupsTotal += fgs.Count;
						if ( og.Count != fgs.Count ) { diffs++; t.Add( "grupos: distinto número", $"{name} #{gi}: {og.Count} vs {fgs.Count}" ); continue; }
						for ( var i = 0; i < og.Count; i++ )
						{
							var a = og[i];
							var b = fgs[i];
							trianglesTotal += b.TriangleCount;
							var same = a.Material == b.Material && a.FramesToLive == b.FramesToLive && a.ThinAxis == b.ThinAxis
								&& a.TriangleCount == b.TriangleCount && Close( a.BoundingSize, b.BoundingSize, 1e-6f ) && Close( a.RotationSpeed, b.RotationSpeed, 1e-6f )
								&& SameVec( a.Center, b.Center ) && SameVec( a.Min, b.Min ) && SameVec( a.Max, b.Max )
								&& SameVec( a.Velocity, b.Velocity ) && SameVec( a.RotationAxis, b.RotationAxis );
							for ( var k = 0; same && k < a.Positions.Count; k++ )
							{
								same &= SameVec( a.Positions[k], b.Positions[k] ) && Close( a.TexCoords[k].U, b.TexCoords[k].x, 1e-6f ) && Close( a.TexCoords[k].V, b.TexCoords[k].y, 1e-6f )
									&& SameVec( a.Colors[k], b.Colors[k] );
							}

							if ( !same ) { diffs++; t.Add( "grupo distinto", $"{name} #{gi} justFaces {justFaces} grupo {i}" ); }
						}
					}
				}
			}
		}

		foreach ( var img in open ) img.Dispose();
		t.Add( "geometrías con Breakable (nuestro = fork)", null, geoms );
		t.Add( "grupos comparados", null, groupsTotal );
		t.Add( "triángulos de los grupos", null, trianglesTotal );
		t.Add( diffs == 0 ? "BreakPieceBuilder: igual" : "BreakPieceBuilder: distinto", null );
	}
}
