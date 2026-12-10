using System.Security.Cryptography;
using System.Text;
using GtaSa.Formats.Data;
using GtaSa.Formats.Img;
using GtaSa.Formats.Map;

/// <summary>Acceso a la instalación en disco: archivos sueltos y los IMG que el juego abre siempre.</summary>
sealed class DiskGameFiles : IGameFiles, IDisposable
{
	readonly string _dir;
	readonly List<ImgArchive> _imgs = new();

	public DiskGameFiles( string dir )
	{
		_dir = dir;
		foreach ( var rel in new[] { "models/gta3.img", "models/gta_int.img" } )
		{
			var p = Path.Combine( dir, rel );
			if ( File.Exists( p ) ) _imgs.Add( new ImgArchive( File.OpenRead( p ) ) );
		}
	}

	public byte[] ReadFile( string path )
	{
		var p = Path.Combine( _dir, path.Replace( '/', Path.DirectorySeparatorChar ) );
		return File.Exists( p ) ? File.ReadAllBytes( p ) : null;
	}

	public IEnumerable<string> ImgEntryNames => _imgs.SelectMany( i => i.Entries.Select( e => e.Name ) );

	public byte[] ReadImgEntry( string name )
	{
		foreach ( var i in _imgs )
			if ( i.Contains( name ) ) return i.Read( name );
		return null;
	}

	public void Dispose() { foreach ( var i in _imgs ) i.Dispose(); }
}

static class MapCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	static string Dir( string[] a )
	{
		for ( var i = 0; i < a.Length; i++ )
		{
			if ( a[i] == "--tsv" ) { i++; continue; }
			if ( !a[i].StartsWith( "--" ) ) return a[i];
		}
		return DefaultGameDir;
	}

	/// <summary>map-census [carpeta] [--list] [--tsv salida]</summary>
	public static int Census( string[] a )
	{
		var dir = Dir( a );
		var list = a.Contains( "--list" );
		string tsv = null;
		var ti = Array.IndexOf( a, "--tsv" );
		if ( ti >= 0 && ti + 1 < a.Length ) tsv = Path.GetFullPath( a[ti + 1] );
		if ( tsv != null && !tsv.Contains( $"{Path.DirectorySeparatorChar}extracted{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase ) )
		{
			Console.Error.WriteLine( "La salida debe estar dentro de una carpeta extracted/." );
			return 1;
		}

		using var files = new DiskGameFiles( dir );
		var map = MapData.Load( files );
		var names = new HashSet<string>( files.ImgEntryNames, StringComparer.OrdinalIgnoreCase );
		// el juego también abre sueltos los de models/generic (vehicle.txd, wheels…); SA no los lista en ningún IMG
		var generic = Path.Combine( dir, "models", "generic" );
		if ( Directory.Exists( generic ) )
			foreach ( var f in Directory.EnumerateFiles( generic ) ) names.Add( Path.GetFileName( f ) );

		Console.WriteLine( $"gta.dat+default.dat: {map.Dat.Entries.Count} líneas; IDE {map.Dat.Paths( DatKind.Ide ).Count()}, IPL {map.Dat.Paths( DatKind.Ipl ).Count()}, " +
			$"IMG {map.Dat.Paths( DatKind.Img ).Count()}, COLFILE {map.Dat.Paths( DatKind.ColFile ).Count()}" );
		foreach ( var m in map.MissingFiles ) Console.WriteLine( $"  FALTA en disco: {m}" );

		// IDE
		var all = map.Ides.SelectMany( i => i.Ide.Objects ).ToList();
		Console.WriteLine( $"\nIDE: {map.Ides.Count} archivos; objs {all.Count( o => o.Kind == IdeObjectKind.Object )}, tobj {all.Count( o => o.Kind == IdeObjectKind.TimeObject )}, " +
			$"anim {all.Count( o => o.Kind == IdeObjectKind.Animated )}; txdp {map.TxdParents.Count}; 2dfx {map.Ides.Sum( i => i.Ide.Effects.Count )}; " +
			$"filas crudas {map.Ides.Sum( i => i.Ide.Raw.Count )} ({string.Join( ", ", map.Ides.SelectMany( i => i.Ide.Raw ).GroupBy( r => r.Section ).Select( g => $"{g.Key} {g.Count()}" ) )})" );
		Console.WriteLine( $"  ids repetidos: {map.DuplicateIds.Count}" + (map.DuplicateIds.Count > 0 ? " (" + string.Join( ", ", map.DuplicateIds.Distinct().Take( 10 ) ) + ")" : "") );

		var noDff = all.Where( o => !names.Contains( o.Model + ".dff" ) ).ToList();
		var noTxd = all.Where( o => !names.Contains( o.Txd + ".txd" ) ).ToList();
		Console.WriteLine( $"  definiciones sin DFF en los IMG: {noDff.Count}; sin TXD: {noTxd.Count}" );
		foreach ( var o in noDff.Take( list ? int.MaxValue : 8 ) ) Console.WriteLine( $"    sin DFF  {o.Id} {o.Model} ({o.File}:{o.Line})" );
		foreach ( var o in noTxd.Take( list ? int.MaxValue : 8 ) ) Console.WriteLine( $"    sin TXD  {o.Id} {o.Model} txd={o.Txd} ({o.File}:{o.Line})" );

		// padres de TXD: ciclos y padres que no existen
		var badParents = map.TxdParents.Where( p => !names.Contains( p.Value + ".txd" ) ).ToList();
		var cycles = 0;
		foreach ( var p in map.TxdParents.Keys )
		{
			var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase ) { p };
			var cur = p;
			while ( map.TxdParents.TryGetValue( cur, out var par ) )
			{
				if ( !seen.Add( par ) ) { cycles++; break; }
				cur = par;
			}
		}
		Console.WriteLine( $"  txdp con padre sin archivo: {badParents.Count}; ciclos: {cycles}" );

		// IPL
		var texts = map.Ipls.Where( i => i.StaticIpl < 0 ).ToList();
		var streams = map.Ipls.Where( i => i.StaticIpl >= 0 ).ToList();
		Console.WriteLine( $"\nIPL: {texts.Count} de texto, {streams.Count} binarios (stream); sin referencia en gta.dat: {map.UnreferencedImgIpls.Count} ({string.Join( ", ", map.UnreferencedImgIpls )})" );
		Console.WriteLine( $"  instancias: {map.Instances.Count} (texto {texts.Sum( i => i.Ipl.Instances.Count )}, binario {streams.Sum( i => i.Ipl.Instances.Count )})" );
		var truncated = texts.Where( i => i.Ipl.TruncatedAtPath ).Select( i => i.Name ).ToList();
		if ( truncated.Count > 0 ) Console.WriteLine( $"  cortados por sección path (como el juego): {string.Join( ", ", truncated )}" );
		Console.WriteLine( $"  zone {map.Ipls.Sum( i => i.Ipl.Zones.Count )}, cull {map.Ipls.Sum( i => i.Ipl.CullZones.Count )}, occl {map.Ipls.Sum( i => i.Ipl.Occlusions.Count )}, " +
			$"grge {map.Ipls.Sum( i => i.Ipl.Garages.Count )}, enex {map.Ipls.Sum( i => i.Ipl.EntryExits.Count )}, pick {map.Ipls.Sum( i => i.Ipl.Pickups.Count )}, " +
			$"cars {map.Ipls.Sum( i => i.Ipl.CarGens.Count )}, jump {map.Ipls.Sum( i => i.Ipl.StuntJumps.Count )}, tcyc {map.Ipls.Sum( i => i.Ipl.TimeCycleMods.Count )}, " +
			$"auzo {map.Ipls.Sum( i => i.Ipl.AudioZones.Count )}" );

		var skipped = map.Ipls.Where( i => i.Ipl.SkippedLines.Count > 0 ).ToList();
		if ( skipped.Count > 0 ) Console.WriteLine( $"  líneas que el juego descarta (campos de menos): {skipped.Sum( i => i.Ipl.SkippedLines.Count )} en {string.Join( ", ", skipped.Select( i => i.Name ) )}" );
		var interiors = map.Instances.GroupBy( i => i.Inst.Interior ).OrderBy( g => g.Key ).Select( g => $"{g.Key}:{g.Count()}" );
		Console.WriteLine( $"  por interior: {string.Join( " ", interiors )}" );

		var noModel = map.Instances.Where( i => i.Def == null ).ToList();
		Console.WriteLine( $"\nInstancias sin definición en el IDE: {noModel.Count}" );
		foreach ( var i in noModel.Take( list ? int.MaxValue : 8 ) ) Console.WriteLine( $"    id {i.Inst.ModelId} {i.Inst.ModelName} ({map.Ipls[i.Ipl].Name} #{i.IndexInIpl})" );

		var nameMismatch = map.Instances.Where( i => i.Def != null && i.Inst.ModelName != null && !i.Inst.ModelName.Equals( i.Def.Model, StringComparison.OrdinalIgnoreCase ) ).ToList();
		Console.WriteLine( $"Instancias de texto cuyo nombre no coincide con el del IDE: {nameMismatch.Count}" );
		foreach ( var i in nameMismatch.Take( list ? int.MaxValue : 5 ) ) Console.WriteLine( $"    id {i.Inst.ModelId} '{i.Inst.ModelName}' vs IDE '{i.Def.Model}' ({map.Ipls[i.Ipl].Name} #{i.IndexInIpl})" );

		var usedNoDff = map.Instances.Where( i => i.Def != null && !names.Contains( i.Def.Model + ".dff" ) ).ToList();
		var usedNoTxd = map.Instances.Where( i => i.Def != null && !names.Contains( i.Def.Txd + ".txd" ) ).ToList();
		Console.WriteLine( $"Instancias cuyo modelo no tiene DFF: {usedNoDff.Count} ({usedNoDff.Select( i => i.Def.Id ).Distinct().Count()} modelos); sin TXD: {usedNoTxd.Count} ({usedNoTxd.Select( i => i.Def.Id ).Distinct().Count()} modelos)" );
		foreach ( var g in usedNoDff.GroupBy( i => i.Def ).Take( list ? int.MaxValue : 8 ) ) Console.WriteLine( $"    sin DFF  {g.Key.Id} {g.Key.Model} x{g.Count()}" );

		// LOD: fuera de rango, ciclos, cadenas profundas
		var withLod = map.Instances.Count( i => i.Inst.LodIndex >= 0 );
		var cyc = 0; var maxChain = 0;
		var lodSelf = map.Instances.Select( ( mi, gi ) => (mi, gi) ).Count( t => t.mi.Lod == t.gi );
		foreach ( var (mi, gi) in map.Instances.Select( ( mi, gi ) => (mi, gi) ) )
		{
			var n = 0; var cur = mi;
			while ( cur.Lod >= 0 && n <= map.Instances.Count ) { cur = map.Instances[cur.Lod]; n++; }
			if ( n > map.Instances.Count ) cyc++;
			maxChain = Math.Max( maxChain, n );
		}
		var lodTargets = map.Instances.Where( i => i.Lod >= 0 ).Select( i => i.Lod ).Distinct().Count();
		Console.WriteLine( $"\nLOD: {withLod} instancias con lodIndex, {lodTargets} instancias distintas son LOD de otra; fuera de rango: {map.BrokenLods.Count}; ciclos: {cyc}; " +
			$"apuntando a sí mismas: {lodSelf}; cadena más larga: {maxChain}" );
		foreach ( var i in map.BrokenLods.Take( list ? int.MaxValue : 8 ) )
			Console.WriteLine( $"    {map.Ipls[i.Ipl].Name} #{i.IndexInIpl} id {i.Inst.ModelId} lod {i.Inst.LodIndex} (el IPL de texto tiene {map.Ipls[map.Ipls[i.Ipl].StaticIpl >= 0 ? map.Ipls[i.Ipl].StaticIpl : i.Ipl].Ipl.Instances.Count})" );
		// un LOD debe tener un modelo con distancia de dibujo mayor que el modelo detallado que lo usa
		var lodShort = map.Instances.Count( i => i.Lod >= 0 && i.Def != null && map.Instances[i.Lod].Def != null && map.Instances[i.Lod].Def.DrawDistance < i.Def.DrawDistance );
		Console.WriteLine( $"  LOD con distancia de dibujo menor que la del detallado: {lodShort}" );

		if ( tsv != null )
		{
			Directory.CreateDirectory( Path.GetDirectoryName( tsv )! );
			var sb = new StringBuilder();
			foreach ( var i in map.Ipls ) sb.AppendLine( $"{i.Name}\t{i.Ipl.Instances.Count}\t{i.Ipl.CarGens.Count}" );
			File.WriteAllText( tsv, sb.ToString() );
			Console.WriteLine( $"\nconteos por IPL -> {tsv}" );
		}
		var bad = noModel.Count + map.BrokenLods.Count + cyc + map.MissingFiles.Count;
		Console.WriteLine( bad == 0 ? "\nCENSO LIMPIO (sin instancias sin modelo, LOD rotos ni archivos faltantes)" : $"\nCENSO CON PROBLEMAS: {bad}" );
		return bad == 0 ? 0 : 2;
	}

	static string Md5( byte[] b ) => Convert.ToHexString( MD5.HashData( b ) ).ToLowerInvariant();

	/// <summary>
	/// map-hash [carpeta]: una fila por archivo y sección (<c>archivo \t sección \t cuenta \t md5</c>) para validar contra DragonFF
	/// (<c>_scripts/map_validate.py</c>). El md5 de <c>inst</c> cubre id, interior, posición, rotación y LOD de cada instancia (float32 LE);
	/// el de <c>objs</c>/<c>tobj</c>/<c>anim</c> cubre "id|modelo|txd" de cada línea. El resto, solo la cuenta ("-").
	/// </summary>
	public static int Hash( string[] a )
	{
		using var files = new DiskGameFiles( Dir( a ) );
		var map = MapData.Load( files );
		var w = Console.Out;
		foreach ( var (path, ide) in map.Ides )
		{
			foreach ( var (sec, kind) in new[] { ("objs", IdeObjectKind.Object), ("tobj", IdeObjectKind.TimeObject), ("anim", IdeObjectKind.Animated) } )
			{
				var o = ide.Objects.Where( x => x.Kind == kind ).ToList();
				w.WriteLine( $"{path}\t{sec}\t{o.Count}\t{Md5( Encoding.ASCII.GetBytes( string.Join( "\n", o.Select( x => $"{x.Id}|{x.Model}|{x.Txd}" ) ) ) )}" );
			}
			w.WriteLine( $"{path}\ttxdp\t{ide.TxdParents.Count}\t-" );
			w.WriteLine( $"{path}\t2dfx\t{ide.Effects.Count}\t-" );
		}
		foreach ( var li in map.Ipls )
		{
			var ipl = li.Ipl;
			using var ms = new MemoryStream();
			using ( var bw = new BinaryWriter( ms ) )
				foreach ( var i in ipl.Instances )
				{
					bw.Write( i.ModelId ); bw.Write( i.InstanceType );
					bw.Write( i.Pos.X ); bw.Write( i.Pos.Y ); bw.Write( i.Pos.Z );
					bw.Write( i.RotationFile.X ); bw.Write( i.RotationFile.Y ); bw.Write( i.RotationFile.Z ); bw.Write( i.RotationFile.W );
					bw.Write( i.LodIndex );
				}
			w.WriteLine( $"{li.Name}\tinst\t{ipl.Instances.Count}\t{Md5( ms.ToArray() )}" );
			if ( ipl.IsBinary ) { w.WriteLine( $"{li.Name}\tcars\t{ipl.CarGens.Count}\t-" ); continue; }
			w.WriteLine( $"{li.Name}\tzone\t{ipl.Zones.Count}\t-" );
			w.WriteLine( $"{li.Name}\tcull\t{ipl.CullZones.Count}\t-" );
			w.WriteLine( $"{li.Name}\tocc\t{ipl.Occlusions.Count}\t-" );
			w.WriteLine( $"{li.Name}\tgrge\t{ipl.Garages.Count + ipl.SkippedLines.Count}\t-" );
			w.WriteLine( $"{li.Name}\tenex\t{ipl.EntryExits.Count}\t-" );
			w.WriteLine( $"{li.Name}\tpick\t{ipl.Pickups.Count}\t-" );
			w.WriteLine( $"{li.Name}\tjump\t{ipl.StuntJumps.Count}\t-" );
			w.WriteLine( $"{li.Name}\tcars\t{ipl.CarGens.Count}\t-" );
			w.WriteLine( $"{li.Name}\ttcyc\t{ipl.TimeCycleMods.Count}\t-" );
			w.WriteLine( $"{li.Name}\tauzo\t{ipl.AudioZones.Count}\t-" );
		}
		return 0;
	}
}
