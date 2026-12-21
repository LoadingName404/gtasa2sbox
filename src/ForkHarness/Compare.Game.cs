using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	// ---------------------------------------------------------------- comparación genérica por nombre de campo

	static readonly CultureInfo CI = CultureInfo.InvariantCulture;

	/// <summary>Un valor como texto comparable, sea del lector nuestro (RwV3) o del fork (Vector3, Color32...).</summary>
	static string Norm( object o ) => o switch
	{
		null => "",
		float f => f.ToString( "R", CI ),
		double d => d.ToString( "R", CI ),
		bool b => b ? "1" : "0",
		string s => s,
		Enum e => Convert.ToInt64( e, CI ).ToString( CI ),
		Ours.Dff.RwV3 v => $"{Norm( v.X )},{Norm( v.Y )},{Norm( v.Z )}",
		Vector3 v => $"{Norm( v.x )},{Norm( v.y )},{Norm( v.z )}",
		_ => Convert.ToString( o, CI ),
	};

	static bool IsSimple( Type t ) => t.IsPrimitive || t.IsEnum || t == typeof( string ) || t == typeof( Ours.Dff.RwV3 ) || t == typeof( Vector3 );

	/// <summary>Campos y propiedades públicas simples de un objeto, normalizados.</summary>
	static Dictionary<string, string> Flat( object o )
	{
		var d = new Dictionary<string, string>();
		var t = o.GetType();
		foreach ( var f in t.GetFields( BindingFlags.Public | BindingFlags.Instance ) )
			if ( IsSimple( f.FieldType ) ) d[f.Name] = Norm( f.GetValue( o ) );
		foreach ( var p in t.GetProperties( BindingFlags.Public | BindingFlags.Instance ) )
			if ( p.GetIndexParameters().Length == 0 && IsSimple( p.PropertyType ) ) d[p.Name] = Norm( p.GetValue( o ) );
		return d;
	}

	/// <summary>Diferencias por nombre de campo (los nombres distintos se emparejan con <paramref name="alias"/>: nuestro → fork).</summary>
	static List<string> Diff( object ours, object fork, params (string Ours, string Fork)[] alias )
	{
		var a = Flat( ours );
		var b = Flat( fork );
		var map = alias.ToDictionary( x => x.Ours, x => x.Fork );
		var diffs = new List<string>();
		foreach ( var (k, v) in a )
		{
			var kb = map.GetValueOrDefault( k, k );
			if ( !b.TryGetValue( kb, out var w ) ) { diffs.Add( $"sin pareja en el fork: {k}" ); continue; }
			if ( v != w ) diffs.Add( $"{k}: {v} vs {w}" );
		}
		return diffs;
	}

	static string S( params object[] v ) => string.Join( "|", v.Select( Norm ) );

	static bool SameLists( IEnumerable<string> a, IEnumerable<string> b ) => a.SequenceEqual( b );

	// ---------------------------------------------------------------- mapa: IDE, IPL, secciones, orden

	static void Map()
	{
		var t = new Tally();
		ForkMap fork = null;
		Ours.Map.MapData ours = null;
		using var files = new DiskFiles();
		Console.WriteLine( $"  tiempo: nuestro {TimeIt( () => ours = Ours.Map.MapData.Load( files ) ):0} ms · fork {TimeIt( () => fork = new ForkMap() ):0} ms" );
		foreach ( var e in fork.Errors ) t.Add( "error (fork)", e );
		foreach ( var m in fork.MissingFiles ) t.Add( "archivo que falta (fork)", m );

		// default.dat + gta.dat
		var dOurs = ours.Dat.Entries.Select( e => S( e.Kind.ToString(), e.Directive, e.Path, e.Area ) ).ToList();
		var dFork = fork.Dat.Entries.Select( e => S( e.Kind.ToString(), e.Directive, e.Path, e.Area ) ).ToList();
		t.Add( dOurs.SequenceEqual( dFork ) ? "gta.dat + default.dat: líneas iguales" : "gta.dat + default.dat: líneas distintas", dOurs.SequenceEqual( dFork ) ? null : "revisar GameDat" );
		t.Add( "líneas de gta.dat + default.dat", null, dOurs.Count );

		// definiciones
		var forkObjs = fork.Definitions.Values.Where( d => d.IsMapObject ).ToList();
		t.Add( "definiciones de objeto (nuestro, objs+tobj+anim)", null, ours.Objects.Count );
		t.Add( "definiciones de objeto (fork)", null, forkObjs.Count );
		t.Add( "definiciones de otro tipo (fork: cars/peds/weap/hier)", null, fork.Definitions.Count - forkObjs.Count );
		t.Add( "ids repetidos (nuestro)", null, ours.DuplicateIds.Count );
		t.Add( "ids repetidos (fork)", null, fork.DuplicateIds.Count );
		foreach ( var d in forkObjs )
		{
			if ( !ours.Objects.TryGetValue( d.Id, out var o ) ) { t.Add( "definición solo en el fork", $"{d.Id} {d.Model}" ); continue; }
			var kind = o.Kind switch { Ours.Map.IdeObjectKind.Object => Fork.ItemKind.Object, Ours.Map.IdeObjectKind.TimeObject => Fork.ItemKind.TimedObject, _ => Fork.ItemKind.AnimatedObject };
			var bad = new List<string>();
			if ( !o.Model.Equals( d.Model, StringComparison.OrdinalIgnoreCase ) ) bad.Add( "modelo" );
			if ( !o.Txd.Equals( d.Txd, StringComparison.OrdinalIgnoreCase ) ) bad.Add( "txd" );
			if ( kind != d.Kind ) bad.Add( "tipo" );
			if ( o.DrawDistance != d.DrawDistance ) bad.Add( "distancia" );
			if ( !o.DrawDistances.SequenceEqual( d.DrawDistances ) ) bad.Add( "distancias" );
			if ( o.FlagBits != (uint)d.Flags ) bad.Add( "flags" );
			if ( o.TimeOn != d.TimeOn || o.TimeOff != d.TimeOff ) bad.Add( "horas" );
			if ( kind == Fork.ItemKind.AnimatedObject && (o.AnimName ?? "") != (d.Animation ?? "") ) bad.Add( "animación" );
			t.Add( bad.Count == 0 ? "definición igual (todos los campos)" : $"definición distinta: {string.Join( ",", bad )}", bad.Count == 0 ? null : $"{d.Id} {o.Model}" );
			if ( o.Kind == Ours.Map.IdeObjectKind.TimeObject ) t.Add( "tobj con horas" );
			if ( o.DrawDistances.Length > 1 ) t.Add( "objs con varias distancias (mesh count > 1)", o.Model );
			if ( d.Model.Equals( "DYN_SALE_POST", StringComparison.OrdinalIgnoreCase ) ) t.Add( "DYN_SALE_POST", $"distancia {o.DrawDistance} vs {d.DrawDistance}" );
		}
		foreach ( var p in fork.Definitions.Values.Where( d => !d.IsMapObject ).Take( 0 ) ) t.Add( "-", p.Model );

		// IPL: orden, nombres y cuántas instancias
		var ofork = fork.Map;
		t.Add( "IPL cargados (nuestro)", null, ours.Ipls.Count );
		t.Add( "IPL cargados (fork)", null, ofork.Ipls.Count );
		var nOurs = ours.Ipls.Select( l => Path.GetFileNameWithoutExtension( l.Name ).ToLowerInvariant() ).ToList();
		var nFork = ofork.Ipls.Select( l => l.Name.ToLowerInvariant() ).ToList();
		t.Add( nOurs.SequenceEqual( nFork ) ? "orden de los IPL igual" : "orden de los IPL distinto", nOurs.SequenceEqual( nFork ) ? null : $"{string.Join( ",", nOurs.Except( nFork ).Take( 6 ) )} / {string.Join( ",", nFork.Except( nOurs ).Take( 6 ) )}" );
		var unrefOurs = ours.UnreferencedImgIpls.Select( n => Path.GetFileNameWithoutExtension( n ).ToLowerInvariant() ).OrderBy( x => x ).ToList();
		var unrefFork = ofork.UnreferencedStreams.Select( n => Path.GetFileNameWithoutExtension( n ).ToLowerInvariant() ).OrderBy( x => x ).ToList();
		t.Add( unrefOurs.SequenceEqual( unrefFork ) ? $"IPL de los IMG que ningún IPL de texto pide: iguales ({unrefFork.Count}: {string.Join( ", ", unrefFork )})" : "IPL sin referencia: distintos", unrefOurs.SequenceEqual( unrefFork ) ? null : $"{string.Join( ",", unrefOurs )} / {string.Join( ",", unrefFork )}" );

		// instancias, una por una en el mismo orden
		t.Add( "instancias (nuestro)", null, ours.Instances.Count );
		t.Add( "instancias (fork)", null, ofork.Instances.Count );
		if ( ours.Instances.Count == ofork.Instances.Count )
		{
			for ( int i = 0; i < ours.Instances.Count; i++ )
			{
				var a = ours.Instances[i].Inst;
				var b = ofork.Instances[i];
				bool same = a.ModelId == b.Id && V3( a.Pos, b.Position ) && a.RotationFile.X == b.Rotation.x && a.RotationFile.Y == b.Rotation.y && a.RotationFile.Z == b.Rotation.z
					&& a.RotationFile.W == -b.Rotation.w && a.LodIndex == b.Lod && a.InstanceType == (uint)b.Interior;
				t.Add( same ? "instancia igual (id, pos, rot, lod, flags completos)" : "instancia distinta", same ? null : $"#{i} id {a.ModelId}" );
				if ( same && (a.RedundantStream != b.RedundantStream || a.DontStream != b.DontStream || a.Underwater != b.Underwater || a.Tunnel != b.Tunnel || a.TunnelTransition != b.TunnelTransition || a.Interior != b.Area) )
					t.Add( "flags de instancia distintos (RedundantStream, DontStream, Underwater, Tunnel, TunnelTransition, Area)", $"#{i}" );
			}
		}
		// LOD enlazados
		var linkedOurs = new SortedSet<int>( ours.Instances.Where( m => m.Lod >= 0 ).Select( m => m.Lod ) );
		var linkedFork = new SortedSet<int>( ofork.LinkedLods );
		t.Add( "LOD enlazados (nuestro)", null, linkedOurs.Count );
		t.Add( "LOD enlazados (fork)", null, linkedFork.Count );
		t.Add( linkedOurs.SetEquals( linkedFork ) ? "LOD enlazados: mismos índices" : "LOD enlazados: índices distintos", linkedOurs.SetEquals( linkedFork ) ? null : "" );
		var marked = Enumerable.Range( 0, ofork.Instances.Count ).Where( i => ofork.Instances[i].IsLod ).ToList();
		t.Add( "instancias marcadas LOD (fork)", null, marked.Count );
		t.Add( marked.All( linkedFork.Contains ) && marked.Count == linkedFork.Count ? "marcadas LOD = enlazadas (sin LOD por nombre en SA)" : "marcadas LOD distintas de las enlazadas", marked.Count == linkedFork.Count ? null : $"{marked.Count} vs {linkedFork.Count}" );

		// secciones de cada IPL
		var oursByName = ours.Ipls.ToDictionary( l => (Path.GetFileNameWithoutExtension( l.Name ).ToLowerInvariant(), l.StaticIpl >= 0), l => l.Ipl );
		foreach ( var ipl in ofork.Ipls )
		{
			var key = (ipl.Name.ToLowerInvariant(), ipl.IsStream);
			if ( !oursByName.TryGetValue( key, out var o ) || !fork.IplBytes.TryGetValue( key, out var bytes ) ) { t.Add( "IPL sin pareja para las secciones", ipl.Name ); continue; }
			try
			{
				var s = Fork.MapSections.Read( new MemoryStream( bytes, false ) );
				SectionsCompare( t, ipl.Name, o, s );
			}
			catch ( Exception ex ) { t.Add( "error (fork) en secciones", $"{ipl.Name}: {ex.GetType().Name} {ex.Message}" ); }
		}

		t.Print();
	}

	static void SectionsCompare( Tally t, string name, Ours.Map.IplFile o, Fork.MapSections f )
	{
		void Cmp( string what, IEnumerable<string> a, IEnumerable<string> b )
		{
			var la = a.ToList(); var lb = b.ToList();
			bool same = la.SequenceEqual( lb );
			if ( la.Count > 0 || lb.Count > 0 ) t.Add( "elementos de " + what, null, lb.Count );
			t.Add( same ? $"sección {what} igual" : $"sección {what} distinta", same ? null : $"{name}: {la.Count} vs {lb.Count}" );
		}
		Cmp( "zone", o.Zones.Select( z => S( z.Name, z.Type, z.Min, z.Max, z.Level, z.Text ) ), f.Zones.Select( z => S( z.Name, z.Type, z.Min, z.Max, z.Level, z.Text ) ) );
		Cmp( "cull", o.CullZones.Select( z => S( z.Center, z.Unknown, z.Length, z.Bottom, z.Width, z.Unknown2, z.ZTop, z.Flags, z.HasMirror, z.MirrorDirection, z.Cm ) ),
			f.CullZones.Select( z => S( z.Center, z.Unknown, z.Length, z.Bottom, z.Width, z.Unknown2, z.ZTop, z.Flags, z.HasMirror, z.MirrorDirection, z.Cm ) ) );
		Cmp( "occl", o.Occlusions.Select( z => S( z.CenterX, z.CenterY, z.BottomZ, z.Width, z.Length, z.Height, z.RotZ, z.RotY, z.RotX, z.Flags ) ),
			f.Occlusions.Select( z => S( z.CenterX, z.CenterY, z.BottomZ, z.Width, z.Length, z.Height, z.RotZ, z.RotY, z.RotX, z.Flags ) ) );
		Cmp( "grge", o.Garages.Select( z => S( z.P1, z.P2, z.FrontX, z.FrontY, z.Flags, z.Type, z.Name ) ), f.Garages.Select( z => S( z.Corner1, z.Corner2, z.FrontX, z.FrontY, z.Flags, z.Type, z.Name ) ) );
		Cmp( "enex", o.EntryExits.Select( z => S( z.Enter, z.Exit, z.EnterAngle, z.ExitAngle, z.RangeX, z.RangeY, z.Unused, z.Area, z.Flags, z.SkyColor, z.NumPeds, z.TimeOn, z.TimeOff, z.Name ) ),
			f.EntryExits.Select( z => S( z.Enter, z.Exit, z.EnterAngle, z.ExitAngle, z.RangeX, z.RangeY, z.Unused, z.Area, z.Flags, z.SkyColor, z.NumPeds, z.TimeOn, z.TimeOff, z.Name ) ) );
		Cmp( "pick", o.Pickups.Select( z => S( z.WeaponType, z.Pos ) ), f.Pickups.Select( z => S( z.Type, z.Position ) ) );
		Cmp( "cars", o.CarGens.Select( z => S( z.Pos, z.Angle, z.ModelId, z.Color1, z.Color2, z.Flags, z.AlarmChance, z.DoorLockChance, z.MinDelay, z.MaxDelay ) ),
			f.CarGenerators.Select( z => S( z.Position, z.Angle, z.ModelId, z.Color1, z.Color2, z.Flags, z.AlarmChance, z.DoorLockChance, z.MinDelay, z.MaxDelay ) ) );
		Cmp( "jump", o.StuntJumps.Select( z => S( z.StartMin, z.StartMax, z.TargetMin, z.TargetMax, z.Camera, z.Reward ) ), f.StuntJumps.Select( z => S( z.StartMin, z.StartMax, z.TargetMin, z.TargetMax, z.Camera, z.Reward ) ) );
		Cmp( "tcyc", o.TimeCycleMods.Select( z => S( z.Min, z.Max, z.FarClip, z.ExtraColor, z.ExtraColorIntensity, z.FalloffDist, z.LodDistMult ) ),
			f.TimeCycleBoxes.Select( z => S( z.Min, z.Max, z.FarClip, z.ExtraColor, z.ExtraColorIntensity, z.FalloffDistance, z.LodDistanceMultiplier ) ) );
		Cmp( "auzo", o.AudioZones.Select( z => S( z.Name, z.Id, z.Flags, z.IsBox, z.A, z.B, z.Radius ) ), f.AudioZones.Select( z => S( z.Name, z.Id, z.Flags, z.IsBox, z.A, z.B, z.Radius ) ) );
		if ( o.SkippedLines.Count != f.SkippedLines ) t.Add( "líneas descartadas distintas", $"{name}: {o.SkippedLines.Count} vs {f.SkippedLines}" );
		if ( o.TruncatedAtPath != f.TruncatedAtPath ) t.Add( "corte en 'path' distinto", name );
		if ( o.TruncatedAtPath ) t.Add( "IPL cortados en la sección path" );
	}

	// ---------------------------------------------------------------- timecyc

	static void TimeCyc()
	{
		var t = new Tally();
		var bytes = File.ReadAllBytes( Path.Combine( Dir, "data/timecyc.dat" ) );
		var ours = Ours.Data.TimeCycFile.Parse( bytes );
		var fork = Fork.TimeCycle.Read( new MemoryStream( bytes ), Fork.GameVersion.SanAndreas );

		t.Add( $"climas (fork: {string.Join( ",", fork.Weathers.Take( 3 ) )}…)", null, fork.Weathers.Count );
		t.Add( "horas por clima (fork)", null, fork.Slots );
		t.Add( ours.Warnings.Count == fork.Warnings.Count ? "avisos: misma cuenta" : "avisos: cuenta distinta", ours.Warnings.Count == fork.Warnings.Count ? null : $"{ours.Warnings.Count} vs {fork.Warnings.Count}" );
		foreach ( var w in fork.Warnings ) t.Add( "aviso del fork", w );
		bool C( byte r, byte g, byte b, Color c ) => MathF.Abs( r / 255f - c.r ) < 1e-6f && MathF.Abs( g / 255f - c.g ) < 1e-6f && MathF.Abs( b / 255f - c.b ) < 1e-6f;
		bool C4( byte r, byte g, byte b, byte a, Color c ) => C( r, g, b, c ) && MathF.Abs( a / 255f - c.a ) < 1e-6f;

		for ( int w = 0; w < Ours.Data.TimeCycFile.Weathers; w++ )
		{
			for ( int h = 0; h < Ours.Data.TimeCycFile.Hours; h++ )
			{
				var a = ours.Entries[h, w];
				var b = fork.GetRow( w, h );
				void Check( string what, bool ok ) => t.Add( ok ? $"{what} igual" : $"{what} distinto", ok ? null : $"clima {w} hora {h}" );
				Check( "Amb", C( a.AmbR, a.AmbG, a.AmbB, b.Ambient ) );
				Check( "AmbObj", C( a.AmbObjR, a.AmbObjG, a.AmbObjB, b.ObjectAmbient ) );
				Check( "Dir", C( a.DirR, a.DirG, a.DirB, b.Directional ) );
				Check( "SkyTop", C( a.SkyTopR, a.SkyTopG, a.SkyTopB, b.SkyTop ) );
				Check( "SkyBot", C( a.SkyBotR, a.SkyBotG, a.SkyBotB, b.SkyBottom ) );
				Check( "SunCore", C( a.SunCoreR, a.SunCoreG, a.SunCoreB, b.SunCore ) );
				Check( "SunCorona", C( a.SunCoronaR, a.SunCoronaG, a.SunCoronaB, b.SunCorona ) );
				Check( "SunSize (int8 / 10)", a.SunSize / 10f == b.SunSize );
				Check( "SpriteSize (int8)", a.SpriteSize == b.SpriteSize );
				Check( "SpriteBrightness (int8)", a.SpriteBrightness == b.SpriteBrightness );
				Check( "Sombras (3 bytes)", a.ShadowStrength == b.ShadowStrength && a.LightShadowStrength == b.LightShadowStrength && a.PoleShadowStrength == b.PoleShadowStrength );
				Check( "FarClip", a.FarClip == b.FarClip );
				Check( "FogStart", a.FogStart == b.FogStart );
				Check( "LightsOnGround", a.LightsOnGroundBrightness == b.LightsOnGroundBrightness );
				Check( "LowClouds", C( a.LowCloudsR, a.LowCloudsG, a.LowCloudsB, b.LowClouds ) );
				Check( "BottomClouds", C( a.FluffyCloudsBottomR, a.FluffyCloudsBottomG, a.FluffyCloudsBottomB, b.BottomClouds ) );
				Check( "Water (con alfa)", C4( a.WaterR, a.WaterG, a.WaterB, a.WaterA, b.Water ) );
				Check( "PostFx1", C4( a.PostFx1R, a.PostFx1G, a.PostFx1B, a.PostFx1A, b.PostFx1 ) );
				Check( "PostFx2", C4( a.PostFx2R, a.PostFx2G, a.PostFx2B, a.PostFx2A, b.PostFx2 ) );
				Check( "CloudAlpha, HighLightMinIntensity, WaterFogAlpha", a.CloudAlpha == b.CloudAlpha && a.HighLightMinIntensity == b.HighLightMinIntensity && a.WaterFogAlpha == b.WaterFogAlpha );
				Check( "DirectionalMult", a.HasDirectionalMult == b.HasDirectionalMult && (!a.HasDirectionalMult || a.DirectionalMult == b.DirectionalMult) );
				Check( "línea y campos leídos", a.Line == b.Line && a.FieldsRead == b.FieldsRead );
				var sa = ours.Scanned[h, w];
				var sb = fork.GetScanned( w, h );
				Check( "52 valores del sscanf", sb is not null && sa.Length == sb.Length && sa.Zip( sb ).All( p => (float)p.First == (float)p.Second ) );
			}
		}
		t.Add( "columnas que lee nuestro lector por fila (de 52)", null, ours.Entries[0, 0].FieldsRead );
		t.Print();
	}

	// ---------------------------------------------------------------- water.dat

	static void Water()
	{
		var t = new Tally();
		var bytes = File.ReadAllBytes( Path.Combine( Dir, "data/water.dat" ) );
		var ours = Ours.Data.WaterDatFile.Parse( bytes );
		var fork = Fork.WaterData.ReadWaterDat( new MemoryStream( bytes ) );
		t.Add( "polígonos (nuestro)", null, ours.Polygons.Count );
		t.Add( "polígonos (fork)", null, fork.Polygons.Count );
		t.Add( "detalles por polígono (fork)", null, fork.Details.Count );
		t.Add( "polígonos invisibles (flag bit 0 = 0)", null, ours.Polygons.Count( p => p.Invisible ) );
		for ( int i = 0; i < Math.Min( ours.Polygons.Count, fork.Polygons.Count ); i++ )
		{
			var a = ours.Polygons[i].Vertices;
			var b = fork.Polygons[i];
			int[] order = a.Length == 4 ? [0, 1, 3, 2] : [0, 1, 2];
			bool same = a.Length == b.Length && order.Select( ( o, k ) => a[o].X == b[k].x && a[o].Y == b[k].y && a[o].Z == b[k].z ).All( x => x );
			t.Add( same ? "polígono igual" : "polígono distinto", same ? null : $"línea {ours.Polygons[i].Line}" );

			var d = fork.Details[i];
			var op = ours.Polygons[i];
			bool detail = d.Line == op.Line && d.Flags == op.Flags && d.Invisible == op.Invisible && d.LimitedDepth == op.LimitedDepth && d.IsQuad == op.IsQuad && d.Vertices.Length == a.Length
				&& a.Select( ( v, k ) => v.X == d.Vertices[k].Position.x && v.Y == d.Vertices[k].Position.y && v.Z == d.Vertices[k].Position.z && v.FlowX == d.Vertices[k].FlowX && v.FlowY == d.Vertices[k].FlowY
					&& v.BigWaves == d.Vertices[k].BigWaves && v.SmallWaves == d.Vertices[k].SmallWaves ).All( x => x );
			t.Add( detail ? "detalle del polígono igual (flags, línea, flujo, olas)" : "detalle del polígono distinto", detail ? null : $"línea {op.Line}" );
		}
		t.Add( "vértices con olas", null, ours.Polygons.Sum( p => p.Vertices.Count( v => v.BigWaves != 0 || v.SmallWaves != 0 ) ) );
		WaterPort( t, ours, fork ); // 03f: el port de CWaterLevel del fork contra el nuestro
		t.Print();
	}

	// ---------------------------------------------------------------- object.dat

	static void ObjectDat()
	{
		var t = new Tally();
		using var files = new DiskFiles();
		var map = Ours.Map.MapData.Load( files );
		var names = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var o in map.Objects.Values ) names.Add( o.Model );
		foreach ( var (_, ide) in map.Ides ) foreach ( var r in ide.Raw ) if ( r.Model != null ) names.Add( r.Model );
		var bytes = File.ReadAllBytes( Path.Combine( Dir, "data/object.dat" ) );
		var ours = Ours.Data.ObjectDatFile.Parse( bytes, names.Contains );
		var fork = Fork.ObjectData.Read( new MemoryStream( bytes ), Fork.GameVersion.SanAndreas, names.Contains );

		t.Add( "líneas de datos (nuestro)", null, ours.Lines.Count );
		t.Add( "líneas de datos (fork)", null, fork.Lines.Count );
		t.Add( "entradas (nuestro)", null, ours.Count );
		t.Add( "entradas (fork)", null, fork.Infos.Count );
		t.Add( "corte con '*' en la misma línea", null, ours.StoppedAtLine == fork.StoppedAtLine ? 1 : 0 );
		if ( ours.StoppedAtLine != fork.StoppedAtLine ) t.Add( "corte distinto", $"{ours.StoppedAtLine} vs {fork.StoppedAtLine}" );

		for ( int i = 0; i < Math.Min( ours.Infos.Count, fork.Infos.Count ); i++ )
		{
			var d = Diff( ours.Infos[i], fork.Infos[i] );
			t.Add( d.Count == 0 ? "entrada de ms_aObjectInfo igual" : "entrada distinta", d.Count == 0 ? null : $"#{i}: {string.Join( "; ", d.Take( 3 ) )}" );
		}
		for ( int i = 0; i < Math.Min( ours.Lines.Count, fork.Lines.Count ); i++ )
		{
			var a = ours.Lines[i]; var b = fork.Lines[i];
			var d = Diff( a, b );
			var di = Diff( a.Info, b.Info );
			bool ok = d.Count == 0 && di.Count == 0;
			t.Add( ok ? "línea igual (campos del sscanf y entrada)" : "línea distinta", ok ? null : $"{a.Model}@{a.Line}: {string.Join( "; ", d.Concat( di ).Take( 3 ) )}" );
		}
		bool idx = ours.ModelIndex.Count == fork.ModelIndex.Count && ours.ModelIndex.All( kv => fork.ModelIndex.TryGetValue( kv.Key, out var v ) && v == kv.Value );
		t.Add( idx ? "modelo → entrada: igual" : "modelo → entrada: distinto", idx ? null : $"{ours.ModelIndex.Count} vs {fork.ModelIndex.Count}" );
		t.Add( "modelos dinámicos", null, fork.ModelIndex.Count );
		t.Print();
	}

	// ---------------------------------------------------------------- surfinfo.dat, surface.dat, surfaud.dat

	static void Surfaces()
	{
		var t = new Tally();
		byte[] B( string r ) => File.Exists( Path.Combine( Dir, r ) ) ? File.ReadAllBytes( Path.Combine( Dir, r ) ) : null;
		var info = B( "data/surfinfo.dat" ); var aud = B( "data/surfaud.dat" ); var adh = B( "data/surface.dat" );
		var ours = Ours.Data.SurfaceTable.Parse( info, aud, adh );
		var fork = Fork.SurfaceTable.Read( new MemoryStream( info ), aud is null ? null : new MemoryStream( aud ), adh is null ? null : new MemoryStream( adh ) );
		t.Add( "superficies", null, Fork.SurfaceTable.Count );
		t.Add( Ours.Data.SurfaceTable.Names.SequenceEqual( Fork.SurfaceTable.Names ) ? "nombres de superficie: iguales (179)" : "nombres de superficie: distintos", null );
		for ( int i = 0; i < Fork.SurfaceTable.Count; i++ )
		{
			var d = Diff( ours.Surfaces[i], fork.Surfaces[i] );
			t.Add( d.Count == 0 ? "superficie igual (todos los campos)" : "superficie distinta", d.Count == 0 ? null : $"{i} {Fork.SurfaceTable.Names[i]}: {string.Join( "; ", d.Take( 3 ) )}" );
		}
		bool lim = true;
		for ( int i = 0; i < 6; i++ ) for ( int j = 0; j < 6; j++ ) lim &= ours.AdhesiveLimits[i, j] == fork.AdhesiveLimits[i, j];
		t.Add( lim ? "límites de adherencia: iguales" : "límites de adherencia: distintos", null );
		t.Add( ours.UnknownNames.SequenceEqual( fork.UnknownNames ) ? "nombres desconocidos: iguales" : "nombres desconocidos: distintos", null );
		t.Print();
	}

	// ---------------------------------------------------------------- plants.dat y procobj.dat

	static void Plants()
	{
		var t = new Tally();
		var pb = File.ReadAllBytes( Path.Combine( Dir, "data/plants.dat" ) );
		var ours = Ours.Plants.PlantsFile.Parse( pb );
		var fork = Fork.PlantsData.Read( new MemoryStream( pb ) );
		t.Add( "superficies de plants.dat (nuestro)", null, ours.Surfaces.Count );
		t.Add( "superficies de plants.dat (fork)", null, fork.Surfaces.Count );
		t.Add( ours.Rows == fork.Rows ? "filas de plants.dat: iguales" : "filas de plants.dat: distintas", null );
		for ( int i = 0; i < Math.Min( ours.Surfaces.Count, fork.Surfaces.Count ); i++ )
		{
			var a = ours.Surfaces[i]; var b = fork.Surfaces[i];
			var bad = new List<string>();
			if ( a.SurfaceId != b.SurfaceId || a.SlotId != b.SlotId ) bad.Add( "id/slot" );
			for ( int k = 0; k < 3; k++ ) bad.AddRange( Diff( a.Plants[k], b.Plants[k], ("ScaleVarXY", "ScaleVariationXY"), ("ScaleVarZ", "ScaleVariationZ") ) );
			t.Add( bad.Count == 0 ? "superficie con plantas igual" : "superficie con plantas distinta", bad.Count == 0 ? null : $"{a.SurfaceId}: {string.Join( "; ", bad.Take( 3 ) )}" );
		}
		bool get = Enumerable.Range( 0, Ours.Plants.PlantsFile.MaxSurfaceId ).All( id => (ours.Get( id )?.SurfaceId) == (fork.Get( id )?.SurfaceId) );
		t.Add( get ? "Get( superficie ): igual" : "Get( superficie ): distinto", null );

		var ob = File.ReadAllBytes( Path.Combine( Dir, "data/procobj.dat" ) );
		var po = Ours.Plants.ProcObjFile.Parse( ob );
		var pf = Fork.ProcObjectData.Read( new MemoryStream( ob ) );
		t.Add( "definiciones de procobj.dat (nuestro)", null, po.Defs.Count );
		t.Add( "definiciones de procobj.dat (fork)", null, pf.Definitions.Count );
		for ( int i = 0; i < Math.Min( po.Defs.Count, pf.Definitions.Count ); i++ )
		{
			var d = Diff( po.Defs[i], pf.Definitions[i], ("MinDist", "MinDistance"), ("MinRotRad", "MinRotation"), ("MaxRotRad", "MaxRotation"), ("InvSpacingSquared", "InverseSpacingSquared"), ("MinDistSquared", "MinDistanceSquared") );
			t.Add( d.Count == 0 ? "procobj igual (todos los campos)" : "procobj distinto", d.Count == 0 ? null : $"{po.Defs[i].Model}@{po.Defs[i].Line}: {string.Join( "; ", d.Take( 3 ) )}" );
		}
		t.Print();
	}
}
