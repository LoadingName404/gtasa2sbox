using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	/// <summary>
	/// Lo que hace <c>GTAMount.Load</c> del fork con default.dat, gta.dat, los IDE y los IPL (esa clase es del mount y no compila
	/// fuera de s&amp;box): <c>GameDat</c> → definiciones → IPL de texto y de los IMG → <c>MapInstances</c>.
	/// </summary>
	sealed class ForkMap
	{
		public Fork.GameDat Dat;
		public readonly List<Fork.ItemDefinition> AllDefinitions = new();
		public readonly Dictionary<int, Fork.ItemDefinition> Definitions = new();
		public readonly List<int> DuplicateIds = new();
		public readonly List<string> Errors = new();
		public readonly List<string> MissingFiles = new();
		/// <summary>Los bytes de cada IPL, por nombre (minúsculas, sin carpeta ni extensión) y si es un stream de un IMG.</summary>
		public readonly Dictionary<(string Name, bool Stream), byte[]> IplBytes = new();
		public Fork.MapInstances Map;
		/// <summary>Cada IDE en el orden del .dat: ruta, sus definiciones, líneas txdp y líneas 2dfx.</summary>
		public readonly List<(string Path, List<Fork.ItemDefinition> Defs, int TxdParents, int Effects)> Ides = new();
		/// <summary>El nombre de cada IPL como lo muestra la herramienta nuestra: la ruta del .dat, o el nombre de la entrada del IMG.</summary>
		public readonly Dictionary<(string Name, bool Stream), string> IplNames = new();

		public ForkMap()
		{
			Dat = Fork.GameDat.Combine( ReadDat( "data/default.dat" ), ReadDat( "data/gta.dat" ) );

			foreach ( var path in Dat.Paths( Fork.GameDatKind.Ide ) )
			{
				try
				{
					using var s = Open( path );
					if ( s is null ) { MissingFiles.Add( path ); continue; }
					var contents = Fork.ItemDefinitions.Read( s, Fork.GameVersion.SanAndreas );
					Ides.Add( (path, contents.Definitions, contents.TxdParents.Count, contents.Effects.Count) );
					foreach ( var def in contents.Definitions )
					{
						AllDefinitions.Add( def );
						if ( !Definitions.TryAdd( def.Id, def ) ) DuplicateIds.Add( def.Id );
					}
				}
				catch ( Exception ex ) { Errors.Add( $"{path}: {ex.GetType().Name} {ex.Message}" ); }
			}

			var streams = new List<(string Name, List<Fork.ItemInstance> Items)>();
			var archives = Dat.Paths( Fork.GameDatKind.Img ).Concat( Dat.Paths( Fork.GameDatKind.CdImage ) ).Concat( ["models/gta3.img", "models/gta_int.img"] ).Distinct( StringComparer.OrdinalIgnoreCase ).ToList();
			foreach ( var rel in archives )
			{
				if ( !File.Exists( Path.Combine( Dir, rel ) ) ) { MissingFiles.Add( rel ); continue; }
				using var archive = new Fork.ImgArchive( Fs, rel );
				foreach ( var e in archive.Entries.Where( e => e.Size > 0 && e.Name.EndsWith( ".ipl", StringComparison.OrdinalIgnoreCase ) ) )
				{
					var name = Path.GetFileNameWithoutExtension( e.Name ).ToLowerInvariant();
					try
					{
						using var ms = new MemoryStream();
						using ( var s = archive.Open( e ) ) s.CopyTo( ms );
						var bytes = ms.ToArray();
						IplBytes[(name, true)] = bytes;
						IplNames[(name, true)] = e.Name;
						streams.Add( (name, Fork.ItemPlacements.Read( new MemoryStream( bytes, false ), Fork.GameVersion.SanAndreas )) );
					}
					catch ( Exception ex ) { Errors.Add( $"{e.Name}: {ex.GetType().Name} {ex.Message}" ); }
				}
			}

			var text = new List<(string Name, List<Fork.ItemInstance> Items)>();
			foreach ( var path in Dat.Paths( Fork.GameDatKind.Ipl ) )
			{
				try
				{
					var full = Path.Combine( Dir, path );
					if ( !File.Exists( full ) ) { MissingFiles.Add( path ); continue; }
					var bytes = File.ReadAllBytes( full );
					var name = Path.GetFileNameWithoutExtension( path );
					IplBytes[(name.ToLowerInvariant(), false)] = bytes;
					IplNames[(name.ToLowerInvariant(), false)] = path;
					text.Add( (name, Fork.ItemPlacements.Read( new MemoryStream( bytes, false ), Fork.GameVersion.SanAndreas )) );
				}
				catch ( Exception ex ) { Errors.Add( $"{path}: {ex.GetType().Name} {ex.Message}" ); }
			}

			Map = Fork.MapInstances.Build( Fork.GameVersion.SanAndreas, text, streams, id => Definitions.GetValueOrDefault( id )?.Model.Contains( "lod", StringComparison.OrdinalIgnoreCase ) == true );
		}

		static Fork.GameDat ReadDat( string rel )
		{
			using var s = File.OpenRead( Path.Combine( Dir, rel ) );
			return Fork.GameDat.Read( s );
		}

		static Stream Open( string rel )
		{
			var p = Path.Combine( Dir, rel );
			return File.Exists( p ) ? File.OpenRead( p ) : null;
		}
	}
}
