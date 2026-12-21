// Arnés de la tarea 03b: corre los lectores de la rama renderware (enlazados desde el clon del fork, no copiados) al lado
// de los nuestros (src/GtaSaFormats) sobre toda la instalación y cuenta diferencias. Solo lee el juego.
//
//   dotnet src/ForkHarness/bin/Release/net11.0/ForkHarness.dll <img|txd|dff|col|map|timecyc|water|objectdat|surfaces|plants|ifp|object-health|all> [carpeta del juego]

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";
	static readonly string[] Imgs = { "models/gta3.img", "models/gta_int.img", "models/player.img", "models/cutscene.img" };

	static string Dir;
	static Sandbox.BaseFileSystem Fs;

	public static int Main( string[] args )
	{
		Console.OutputEncoding = new System.Text.UTF8Encoding( false );
		var cmd = args.Length > 0 ? args[0] : "all";
		bool hash = Array.IndexOf( HashCommands, cmd ) >= 0;
		Dir = hash ? DirFromArgs( args[1..] ) : args.Length > 1 && !cmd.StartsWith( "diag-" ) ? args[1] : DefaultGameDir;

		// LocalFileSystem es internal en Sandbox.Filesystem: el fork la recibe del motor (context.GetFileSystem)
		var type = typeof( Sandbox.BaseFileSystem ).Assembly.GetType( "Sandbox.LocalFileSystem" );
		Fs = (Sandbox.BaseFileSystem)Activator.CreateInstance( type, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance, null, new object[] { Dir, false }, null );

		if ( hash ) return RunHash( cmd, args[1..] );
		if ( cmd == "diag-dff" ) { DiagDff( args[1] ); return 0; }
		if ( cmd == "diag-iii-vc" ) { DiagIiiVc(); return 0; }
		if ( cmd == "diag-col" ) { DiagCol( args[1], args[2] ); return 0; }

		var commands = new (string Name, Action Run)[]
		{
			("img", Img), ("txd", Txd), ("dff", Dff), ("col", Col), ("map", Map), ("timecyc", TimeCyc), ("water", Water), ("fx2d", Fx2d), ("enex", Enex), ("plants-port", PlantsPort), ("objects-port", ObjectsPort), ("object-health", ObjectHealth), ("objectdat", ObjectDat), ("surfaces", Surfaces), ("plants", Plants), ("ifp", Ifp),
		};

		foreach ( var (name, run) in commands )
		{
			if ( cmd != "all" && cmd != name ) continue;
			Console.WriteLine( $"===== {name} =====" );
			var sw = Stopwatch.StartNew();
			run();
			Console.WriteLine( $"({name}: {sw.Elapsed.TotalSeconds:0.0} s)" );
		}
		return 0;
	}

	// ---------------------------------------------------------------- utilidades

	static string Rel( string full ) => Path.GetRelativePath( Dir, full ).Replace( '\\', '/' );

	/// <summary>Todas las entradas con una extensión: de los IMG y sueltas bajo la carpeta del juego.</summary>
	static IEnumerable<(string Label, byte[] Data)> All( string ext, params string[] looseRoots )
	{
		foreach ( var rel in Imgs.Append( "anim/anim.img" ) )
		{
			var p = Path.Combine( Dir, rel );
			if ( !File.Exists( p ) ) continue;
			using var img = new Ours.Img.ImgArchive( File.OpenRead( p ) );
			foreach ( var e in img.Entries )
				if ( e.Name.EndsWith( ext, StringComparison.OrdinalIgnoreCase ) )
					yield return ($"{rel}:{e.Name}", img.Read( e ));
		}
		foreach ( var root in looseRoots )
		{
			var r = Path.Combine( Dir, root );
			if ( !System.IO.Directory.Exists( r ) ) continue;
			foreach ( var f in System.IO.Directory.EnumerateFiles( r, "*" + ext, SearchOption.AllDirectories ) )
				yield return (Rel( f ), File.ReadAllBytes( f ));
		}
	}

	sealed class Tally
	{
		public readonly SortedDictionary<string, int> Counts = new();
		readonly Dictionary<string, List<string>> examples = new();
		public void Add( string key, string example = null, int n = 1 )
		{
			Counts[key] = Counts.GetValueOrDefault( key ) + n;
			if ( example is null ) return;
			if ( !examples.TryGetValue( key, out var l ) ) examples[key] = l = new();
			if ( l.Count < 4 ) l.Add( example );
		}
		public void Print()
		{
			foreach ( var (k, v) in Counts )
			{
				Console.WriteLine( $"  {k,-58} {v,10:N0}" );
				if ( examples.TryGetValue( k, out var l ) )
					foreach ( var e in l ) Console.WriteLine( $"      ej: {e}" );
			}
		}
	}

	static bool Near( float a, float b, float eps = 1e-4f ) => MathF.Abs( a - b ) <= eps * MathF.Max( 1, MathF.Abs( a ) );

	static double TimeIt( Action a )
	{
		var sw = Stopwatch.StartNew();
		a();
		return sw.Elapsed.TotalMilliseconds;
	}
}
