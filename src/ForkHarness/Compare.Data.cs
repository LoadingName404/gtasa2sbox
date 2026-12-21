using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	sealed class DiskFiles : Ours.Map.IGameFiles, IDisposable
	{
		readonly List<Ours.Img.ImgArchive> imgs = new();
		public DiskFiles()
		{
			foreach ( var rel in new[] { "models/gta3.img", "models/gta_int.img" } )
				imgs.Add( new Ours.Img.ImgArchive( File.OpenRead( Path.Combine( Dir, rel ) ) ) );
		}
		public byte[] ReadFile( string path ) { var p = Path.Combine( Dir, path ); return File.Exists( p ) ? File.ReadAllBytes( p ) : null; }
		public IEnumerable<string> ImgEntryNames => imgs.SelectMany( i => i.Entries.Select( e => e.Name ) );
		public byte[] ReadImgEntry( string name ) => imgs.FirstOrDefault( i => i.Contains( name ) )?.Read( name );
		public void Dispose() { foreach ( var i in imgs ) i.Dispose(); }
	}

}
