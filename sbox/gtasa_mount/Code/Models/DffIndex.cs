using GtaSa.Formats.Img;

namespace GtaSa.Mount;

/// <summary>
/// Índice de modelos: <c>mount://gtasa/models/&lt;dff sin extensión&gt;.vmdl</c> (minúsculas). Al montar solo se leen los
/// directorios de los IMG (nombre, offset, tamaño); el DFF se lee y se arma al pedirlo (<see cref="DffModelLoader"/>).
/// Fuentes: <c>gta3.img</c>, <c>gta_int.img</c> y los <c>models/**/*.dff</c> sueltos. Si un nombre se repite gana el
/// primero. <c>player.img</c> (ropa de CJ) y <c>cutscene.img</c> quedan para las fases de peds y cinemáticas.
/// </summary>
static class DffIndex
{
	static string[] ImgFiles => new[] { "models/gta3.img", "models/gta_int.img" };

	public static int Register( MountContext context, BaseFileSystem fs )
	{
		var names = new HashSet<string>();
		var count = 0;

		foreach ( var imgPath in ImgFiles )
		{
			if ( !fs.FileExists( imgPath ) ) continue;
			try
			{
				using var stream = fs.OpenRead( imgPath );
				using var img = new ImgArchive( stream, leaveOpen: true );
				foreach ( var e in img.Entries )
				{
					if ( !e.Name.EndsWith( ".dff", StringComparison.OrdinalIgnoreCase ) ) continue;
					if ( Add( context, names, e.Name, imgPath, e.Offset, e.Size ) ) count++;
				}
			}
			catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
			{
				context.AddError( $"{imgPath}: {e.Message}" );
			}
		}

		if ( fs.DirectoryExists( "models" ) )
		{
			foreach ( var rel in fs.FindFile( "models", "*.dff", true ) )
			{
				var path = "models/" + rel.Replace( '\\', '/' ).TrimStart( '/' );
				try
				{
					long size;
					using ( var s = fs.OpenRead( path ) ) size = s.Length;
					if ( Add( context, names, System.IO.Path.GetFileName( path ), path, 0, size ) ) count++;
				}
				catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
				{
					context.AddError( $"{path}: {e.Message}" );
				}
			}
		}
		return count;
	}

	static bool Add( MountContext context, HashSet<string> names, string fileName, string file, long offset, long size )
	{
		var model = System.IO.Path.GetFileNameWithoutExtension( fileName ).ToLowerInvariant();
		if ( !names.Add( model ) ) return false;
		// TXD del modelo: null = el del IDE (IdeModelInfo, 02f) y sus padres; si no está en ningún IDE, por nombre (ModelMaterials).
		context.Add( ResourceType.Model, $"models/{model}", new DffModelLoader( file, offset, size, model, null ) );
		return true;
	}
}
