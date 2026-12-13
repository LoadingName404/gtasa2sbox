using System.Diagnostics;
using System.Globalization;
using System.Text;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;
using GtaSa.Formats.World;

/// <summary>
/// objects (tarea 02o): lee <c>object.dat</c> como <c>CObjectData::Initialise</c>, lo cruza con los IDE y los IPL (qué instancias
/// son dinámicas) y recorre los DFF de esos modelos (Breakable PLG, atómico <c>_dam</c>).
/// </summary>
static class ObjectCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	/// <summary>objects [carpeta] [--tsv extracted/..] [--lista] [--modelo nombre] [--pos x,y --radio m]</summary>
	public static int Census( string[] a )
	{
		var dir = DefaultGameDir;
		string tsv = null, one = null;
		var list = false;
		RwV3? pos = null;
		var radius = 150f;
		for ( var i = 0; i < a.Length; i++ )
		{
			if ( a[i] == "--tsv" ) tsv = a[++i];
			else if ( a[i] == "--lista" ) list = true;
			else if ( a[i] == "--modelo" ) one = a[++i];
			else if ( a[i] == "--radio" ) radius = float.Parse( a[++i], CultureInfo.InvariantCulture );
			else if ( a[i] == "--pos" )
			{
				var p = a[++i].Split( ',' ).Select( s => float.Parse( s, CultureInfo.InvariantCulture ) ).ToArray();
				pos = new RwV3( p[0], p[1], p.Length > 2 ? p[2] : 0f );
			}
			else if ( !a[i].StartsWith( "--" ) ) dir = a[i];
		}

		var sw = Stopwatch.StartNew();
		using var files = new DiskGameFiles( dir );
		var map = MapData.Load( files );
		// CModelInfo::GetModelInfo( nombre ): objs/tobj/anim y las demás secciones del IDE (cars, peds, weap, hier).
		var names = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var o in map.Objects.Values ) names.Add( o.Model );
		foreach ( var (_, ide) in map.Ides ) foreach ( var r in ide.Raw ) if ( r.Model != null ) names.Add( r.Model );
		var data = files.ReadFile( "data/object.dat" ) ?? throw new FileNotFoundException( "data/object.dat" );
		var od = ObjectDatFile.Parse( data, names.Contains );
		var parseMs = sw.ElapsedMilliseconds;

		var found = od.Lines.Where( l => l.ModelFound ).ToList();
		Console.WriteLine( $"object.dat: {od.Lines.Count} líneas de datos (corte con '*' en la línea {od.StoppedAtLine}), {found.Count} con modelo, " +
			$"{od.Lines.Count - found.Count} sin modelo; {od.Count} entradas de ms_aObjectInfo (máx. {ObjectDatFile.MaxInfos}); {od.ModelIndex.Count} modelos dinámicos; {parseMs} ms con el mapa" );
		var shortLines = od.Lines.Where( l => l.FieldsRead < 13 ).ToList();
		Console.WriteLine( $"  campos del sscanf: {string.Join( ", ", od.Lines.GroupBy( l => l.FieldsRead ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}" +
			(shortLines.Count > 0 ? $"; con menos de 13: {string.Join( ", ", shortLines.Select( l => $"{l.Model}@{l.Line}" ) )}" : "") );
		var dup = found.GroupBy( l => l.Model, StringComparer.OrdinalIgnoreCase ).Where( g => g.Count() > 1 ).ToList();
		if ( dup.Count > 0 ) Console.WriteLine( $"  modelos repetidos (gana la última línea): {string.Join( ", ", dup.Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		if ( list ) foreach ( var l in od.Lines.Where( l => !l.ModelFound ) ) Console.WriteLine( $"    sin modelo: {l.Model} (línea {l.Line})" );

		var infos = od.ModelIndex.Select( kv => (Model: kv.Key, Info: od.Infos[kv.Value]) ).ToList();
		Console.WriteLine( "Por modelo:" );
		Console.WriteLine( $"  inamovibles (masa ≥ 99998): {infos.Count( x => x.Info.Immovable )}; con masa: {infos.Count( x => !x.Info.Immovable )}" );
		Console.WriteLine( $"  efecto de daño: {string.Join( ", ", infos.GroupBy( x => x.Info.DamageEffect ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		Console.WriteLine( $"  respuesta especial: {string.Join( ", ", infos.GroupBy( x => x.Info.SpecialResponse ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		Console.WriteLine( $"  efecto fx: {string.Join( ", ", infos.Where( x => x.Info.FxType != ObjectFxType.None ).GroupBy( x => $"{x.Info.FxType}:{x.Info.FxName}" ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		Console.WriteLine( $"  explotan: {infos.Count( x => x.Info.CausesExplosion )} [{string.Join( ", ", infos.Where( x => x.Info.CausesExplosion ).Select( x => x.Model ).Take( 20 ) )}]" );
		Console.WriteLine( $"  uproot limit: {string.Join( ", ", infos.Where( x => !x.Info.Immovable ).GroupBy( x => UprootBand( x.Info.UprootLimit ) ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		Console.WriteLine( $"  masa (movibles): {string.Join( ", ", infos.Where( x => !x.Info.Immovable ).GroupBy( x => MassBand( x.Info.Mass ) ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		Console.WriteLine( $"  rotura por bala: {string.Join( ", ", infos.Where( x => (byte)x.Info.DamageEffect >= 200 ).GroupBy( x => x.Info.GunBreakMode ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );

		// IPL: instancias cuyo modelo es dinámico.
		var instances = map.Instances.Where( m => m.Def != null ).ToList();
		var dyn = instances.Where( m => od.ModelIndex.ContainsKey( m.Def.Model ) ).ToList();
		var dynWorld = dyn.Where( m => WorldRules.IsInArea( m.Inst.Interior, WorldRules.AreaNormalWorld ) ).ToList();
		Console.WriteLine( $"Instancias: {instances.Count}; dinámicas (CDummyObject) {dyn.Count} ({dynWorld.Count} en el área 0), de {dyn.Select( m => m.Def.Model ).Distinct( StringComparer.OrdinalIgnoreCase ).Count()} modelos" );
		Console.WriteLine( $"  por efecto: {string.Join( ", ", dyn.GroupBy( m => od.Get( m.Def.Model ).DamageEffect ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		Console.WriteLine( $"  movibles: {dyn.Count( m => !od.Get( m.Def.Model ).Immovable )}; inamovibles: {dyn.Count( m => od.Get( m.Def.Model ).Immovable )}" );
		Console.WriteLine( $"  con distancia de dibujo < 2 (el juego no las hace invisibles: no son CBuilding): {dyn.Count( m => m.Def.DrawDistance < 2f )}" );
		Console.WriteLine( $"  vidrio del IDE (CGlass): {dyn.Count( m => m.Def.Has( IdeFlags.GlassType1 ) || m.Def.Has( IdeFlags.GlassType2 ) )} (tipo 1 invisibles como dummy: {dyn.Count( m => m.Def.Has( IdeFlags.GlassType1 ) && !m.Def.Has( IdeFlags.GlassType2 ) )})" );
		Console.WriteLine( $"  modelos más usados: {string.Join( ", ", dyn.GroupBy( m => m.Def.Model, StringComparer.OrdinalIgnoreCase ).OrderByDescending( g => g.Count() ).Take( 25 ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		if ( pos is { } p0 )
		{
			var near = dyn.Where( m => (m.Inst.Pos - p0).Length < radius && WorldRules.IsInArea( m.Inst.Interior, 0 ) ).ToList();
			Console.WriteLine( $"  a menos de {radius:0} m de {p0}: {near.Count}: {string.Join( ", ", near.GroupBy( m => m.Def.Model, StringComparer.OrdinalIgnoreCase ).OrderByDescending( g => g.Count() ).Select( g => $"{g.Key}×{g.Count()} ({od.Get( g.Key ).DamageEffect}, uproot {od.Get( g.Key ).UprootLimit:0.#})" ) )}" );
		}

		// DFF de los modelos dinámicos que se usan en el mapa: Breakable PLG y atómico _dam.
		sw.Restart();
		int dffs = 0, withBreak = 0, errors = 0, withDam = 0, maxTris = 0, maxMats = 0;
		var breakNoPlg = new List<string>();
		var changeNoDam = new List<string>();
		var trisHist = new SortedDictionary<int, int>();
		var models = dyn.Select( m => m.Def.Model ).Distinct( StringComparer.OrdinalIgnoreCase ).OrderBy( s => s, StringComparer.OrdinalIgnoreCase ).ToList();
		foreach ( var model in models )
		{
			var bytes = files.ReadImgEntry( model + ".dff" );
			if ( bytes == null ) continue;
			dffs++;
			var info = od.Get( model );
			try
			{
				var dff = DffFile.Parse( bytes );
				var atomic = dff.ObjectAtomic();
				var dam = dff.ObjectAtomic( true ) != null;
				if ( dam ) withDam++;
				var b = atomic == null ? null : dff.Geometries[atomic.GeometryIndex].ReadBreakable();
				if ( b != null )
				{
					withBreak++;
					maxTris = Math.Max( maxTris, b.Triangles.Length );
					maxMats = Math.Max( maxMats, b.Materials.Length );
					var band = b.Triangles.Length <= 16 ? 16 : b.Triangles.Length <= 64 ? 64 : b.Triangles.Length <= 256 ? 256 : 1024;
					trisHist[band] = trisHist.GetValueOrDefault( band ) + 1;
				}
				if ( (byte)info.DamageEffect >= 200 && b == null ) breakNoPlg.Add( model );
				if ( (info.DamageEffect == ObjectDamageEffect.ChangeModel || info.DamageEffect == ObjectDamageEffect.ChangeThenSmash) && !dam ) changeNoDam.Add( model );
				if ( one != null && string.Equals( one, model, StringComparison.OrdinalIgnoreCase ) ) Dump( model, info, dff, b );
			}
			catch ( InvalidDataException e )
			{
				errors++;
				Console.WriteLine( $"  {model}.dff: {e.Message}" );
			}
		}
		Console.WriteLine( $"DFF de modelos dinámicos usados: {dffs}, {errors} errores, {withDam} con atómico _dam, {withBreak} con Breakable PLG (máx. {maxTris} triángulos, {maxMats} materiales; " +
			$"triángulos ≤ {string.Join( ", ≤ ", trisHist.Select( kv => $"{kv.Key}: {kv.Value}" ) )}) en {sw.ElapsedMilliseconds} ms" );
		Console.WriteLine( $"  rompibles (200/202) sin Breakable PLG: {breakNoPlg.Count} [{string.Join( ", ", breakNoPlg.Take( 30 ) )}]" );
		Console.WriteLine( $"  cambian de modelo (1/21) sin _dam: {changeNoDam.Count} [{string.Join( ", ", changeNoDam.Take( 30 ) )}]" );

		// Breakable en todo el IMG (incluidos los que object.dat no hace rompibles).
		if ( list )
		{
			sw.Restart();
			int all = 0, allBreak = 0;
			var breakNotDyn = new List<string>();
			foreach ( var name in files.ImgEntryNames.Where( n => n.EndsWith( ".dff", StringComparison.OrdinalIgnoreCase ) ).Distinct( StringComparer.OrdinalIgnoreCase ) )
			{
				all++;
				try
				{
					var dff = DffFile.Parse( files.ReadImgEntry( name ) );
					foreach ( var g in dff.Geometries )
						if ( g.ReadBreakable() != null )
						{
							allBreak++;
							var model = name[..^4];
							var info = od.Get( model );
							if ( info == null || (byte)info.DamageEffect < 200 ) breakNotDyn.Add( model );
							break;
						}
				}
				catch ( InvalidDataException e ) { Console.WriteLine( $"  {name}: {e.Message}" ); }
			}
			Console.WriteLine( $"IMG: {all} DFF, {allBreak} con Breakable PLG; con PLG pero sin efecto 200/202: {breakNotDyn.Count} [{string.Join( ", ", breakNotDyn.Take( 40 ) )}] en {sw.ElapsedMilliseconds} ms" );
		}

		if ( tsv != null ) WriteTsv( tsv, od );
		return errors == 0 ? 0 : 1;
	}

	/// <summary>
	/// breakable-hash [carpeta] --tsv salida: por cada geometría con Breakable PLG de gta3.img y gta_int.img, cuentas y MD5 de cada
	/// arreglo (para <c>_scripts/breakable_validate.py</c>, contra DragonFF).
	/// </summary>
	public static int BreakableHash( string[] a )
	{
		var dir = DefaultGameDir;
		string tsv = null;
		for ( var i = 0; i < a.Length; i++ )
		{
			if ( a[i] == "--tsv" ) tsv = a[++i];
			else if ( !a[i].StartsWith( "--" ) ) dir = a[i];
		}
		if ( tsv == null ) { Console.Error.WriteLine( "falta --tsv" ); return 1; }
		using var files = new DiskGameFiles( dir );
		var sb = new StringBuilder();
		sb.AppendLine( "dff\tgeom\trule\tnv\tnt\tnm\tpos\tuv\tcol\ttris\ttex\tmask\tmatcol" );
		int dffs = 0, geoms = 0, errors = 0;
		static string Md5( byte[] b ) => Convert.ToHexString( System.Security.Cryptography.MD5.HashData( b ) ).ToLowerInvariant();
		foreach ( var name in files.ImgEntryNames.Where( n => n.EndsWith( ".dff", StringComparison.OrdinalIgnoreCase ) ).Distinct( StringComparer.OrdinalIgnoreCase ).OrderBy( n => n, StringComparer.OrdinalIgnoreCase ) )
		{
			DffFile dff;
			try { dff = DffFile.Parse( files.ReadImgEntry( name ) ); }
			catch ( InvalidDataException ) { continue; }
			dffs++;
			for ( var gi = 0; gi < dff.Geometries.Count; gi++ )
			{
				DffBreakable b;
				try { b = dff.Geometries[gi].ReadBreakable(); }
				catch ( InvalidDataException e ) { errors++; Console.WriteLine( $"  {name} geom {gi}: {e.Message}" ); continue; }
				if ( b == null ) continue;
				geoms++;
				var pos = new MemoryStream(); var uv = new MemoryStream(); var col = new MemoryStream(); var tris = new MemoryStream(); var mc = new MemoryStream();
				var w1 = new BinaryWriter( pos ); var w2 = new BinaryWriter( uv ); var w4 = new BinaryWriter( tris ); var w5 = new BinaryWriter( mc );
				foreach ( var p in b.Positions ) { w1.Write( p.X ); w1.Write( p.Y ); w1.Write( p.Z ); }
				foreach ( var t in b.TexCoords ) { w2.Write( t.U ); w2.Write( t.V ); }
				foreach ( var c in b.Colors ) { col.WriteByte( c.R ); col.WriteByte( c.G ); col.WriteByte( c.B ); col.WriteByte( c.A ); }
				foreach ( var t in b.Triangles ) { w4.Write( t.V0 ); w4.Write( t.V1 ); w4.Write( t.V2 ); w4.Write( t.Material ); }
				foreach ( var m in b.Materials ) { w5.Write( m.R ); w5.Write( m.G ); w5.Write( m.B ); }
				w1.Flush(); w2.Flush(); w4.Flush(); w5.Flush();
				sb.Append( name ).Append( '\t' ).Append( gi ).Append( '\t' ).Append( b.PositionRule ).Append( '\t' ).Append( b.Positions.Length ).Append( '\t' )
					.Append( b.Triangles.Length ).Append( '\t' ).Append( b.Materials.Length ).Append( '\t' )
					.Append( Md5( pos.ToArray() ) ).Append( '\t' ).Append( Md5( uv.ToArray() ) ).Append( '\t' ).Append( Md5( col.ToArray() ) ).Append( '\t' )
					.Append( Md5( tris.ToArray() ) ).Append( '\t' ).Append( string.Join( "|", b.Materials.Select( m => m.Texture ) ) ).Append( '\t' )
					.Append( string.Join( "|", b.Materials.Select( m => m.Mask ) ) ).Append( '\t' ).Append( Md5( mc.ToArray() ) ).AppendLine();
			}
		}
		var full = Path.GetFullPath( tsv );
		Directory.CreateDirectory( Path.GetDirectoryName( full ) );
		File.WriteAllText( full, sb.ToString() );
		Console.WriteLine( $"{dffs} DFF, {geoms} geometrías con Breakable PLG, {errors} errores; tsv: {full}" );
		return errors == 0 ? 0 : 1;
	}

	static string UprootBand( float u ) => u <= 0 ? "0" : u < 10 ? "<10" : u < 50 ? "<50" : u < 200 ? "<200" : u < 9999 ? "<9999" : "≥9999";
	static string MassBand( float m ) => m < 10 ? "<10" : m < 50 ? "<50" : m < 200 ? "<200" : m < 1000 ? "<1000" : "≥1000";

	static void Dump( string model, ObjectInfo info, DffFile dff, DffBreakable b )
	{
		Console.WriteLine( $"--- {model}: masa {info.Mass}, giro {info.TurnMass}, aire {info.AirResistance}, elasticidad {info.Elasticity}, uproot {info.UprootLimit}, " +
			$"daño ×{info.ColDamageMultiplier}, efecto {info.DamageEffect}, especial {info.SpecialResponse}, fx {info.FxType} {info.FxName} {info.FxOffset}, " +
			$"smash {info.SmashMultiplier}, rotura {info.BreakVelocity} ±{info.BreakVelocityRand}, bala {info.GunBreakMode}, chispas {info.SparksOnImpact}" );
		if ( b == null ) { Console.WriteLine( "    sin Breakable PLG" ); return; }
		Console.WriteLine( $"    Breakable: regla {b.PositionRule}, {b.Positions.Length} vértices, {b.Triangles.Length} triángulos, materiales: " +
			string.Join( "; ", b.Materials.Select( m => $"{m.Texture}/{m.Mask} ({m.R:0.##},{m.G:0.##},{m.B:0.##})" ) ) );
		foreach ( var justFaces in new[] { false, true } )
		{
			var groups = BreakPieces.Build( b, justFaces, info.BreakVelocity, info.BreakVelocityRand, new Random( 1 ) );
			Console.WriteLine( $"    {(justFaces ? "por caras" : "por material")}: {groups.Count} grupos; " +
				string.Join( "; ", groups.Take( 6 ).Select( g => $"mat {g.Material} {g.TriangleCount} tri centro {g.Center} medio espesor {g.BoundingSize:0.###} vel {g.Velocity}" ) ) );
		}
	}

	/// <summary>Una fila por línea de datos: lo que asignó el sscanf (para <c>_scripts/objectdat_validate.py</c>).</summary>
	static void WriteTsv( string path, ObjectDatFile od )
	{
		var full = Path.GetFullPath( path );
		Directory.CreateDirectory( Path.GetDirectoryName( full ) );
		var sb = new StringBuilder();
		sb.AppendLine( "line\tmodel\tn\tmass\tturn\tair\telast\tsubmerged\tuproot\tdammult\teffect\tspecial\tcam\texplode\tfx\tfxx\tfxy\tfxz\tfxname\tsmash\tbvx\tbvy\tbvz\tbvr\tgun\tsparks\tfound\tindex" );
		string F( float v ) => v.ToString( "R", CultureInfo.InvariantCulture );
		foreach ( var l in od.Lines )
		{
			var i = l.Info;
			sb.Append( l.Line ).Append( '\t' ).Append( l.Model ).Append( '\t' ).Append( l.FieldsRead ).Append( '\t' )
				.Append( string.Join( "\t", new[] { F( i.Mass ), F( i.TurnMass ), F( i.AirResistance ), F( i.Elasticity ), F( l.PercentSubmerged ), F( i.UprootLimit ), F( i.ColDamageMultiplier ) } ) ).Append( '\t' )
				.Append( (int)i.DamageEffect ).Append( '\t' ).Append( (int)i.SpecialResponse ).Append( '\t' ).Append( i.CameraAvoid ).Append( '\t' ).Append( i.CausesExplosion ? 1 : 0 ).Append( '\t' )
				.Append( (int)i.FxType ).Append( '\t' ).Append( F( i.FxOffset.X ) ).Append( '\t' ).Append( F( i.FxOffset.Y ) ).Append( '\t' ).Append( F( i.FxOffset.Z ) ).Append( '\t' )
				.Append( i.FxName ?? "" ).Append( '\t' ).Append( F( i.SmashMultiplier ) ).Append( '\t' )
				.Append( F( i.BreakVelocity.X ) ).Append( '\t' ).Append( F( i.BreakVelocity.Y ) ).Append( '\t' ).Append( F( i.BreakVelocity.Z ) ).Append( '\t' ).Append( F( i.BreakVelocityRand ) ).Append( '\t' )
				.Append( (uint)i.GunBreakMode ).Append( '\t' ).Append( i.SparksOnImpact ).Append( '\t' ).Append( l.ModelFound ? 1 : 0 ).Append( '\t' ).Append( l.Index ).AppendLine();
		}
		File.WriteAllText( full, sb.ToString() );
		Console.WriteLine( $"tsv: {full}" );
	}
}
