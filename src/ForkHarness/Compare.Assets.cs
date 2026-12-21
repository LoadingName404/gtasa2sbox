using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	// ---------------------------------------------------------------- IMG

	static void Img()
	{
		var t = new Tally();
		foreach ( var rel in Imgs.Append( "anim/anim.img" ).Append( "anim/cuts.img" ) )
		{
			var p = Path.Combine( Dir, rel );
			if ( !File.Exists( p ) ) continue;
			using var ours = new Ours.Img.ImgArchive( File.OpenRead( p ) );
			var fork = new Fork.ImgArchive( Fs, rel );
			t.Add( "archivos", rel );
			t.Add( "entradas (nuestro)", null, ours.Count );
			t.Add( "entradas (fork)", null, fork.Entries.Count );
			for ( int i = 0; i < Math.Min( ours.Count, fork.Entries.Count ); i++ )
			{
				var a = ours.Entries[i];
				var b = fork.Entries[i];
				if ( a.Name != b.Name ) t.Add( "nombre distinto", $"{rel}:{a.Name} / {b.Name}" );
				else if ( a.Offset != b.Offset || a.Size != b.Size ) t.Add( "offset/tamaño distinto", $"{rel}:{a.Name}" );
				else t.Add( "iguales" );

				// los bytes de una muestra
				if ( i % 97 == 0 && a.Size > 0 )
				{
					var x = ours.Read( a );
					using var s = fork.Open( b );
					var y = new byte[s.Length];
					s.ReadExactly( y );
					t.Add( x.AsSpan().SequenceEqual( y ) ? "bytes iguales (muestra)" : "bytes distintos (muestra)", x.Length == y.Length ? null : $"{a.Name} {x.Length} vs {y.Length}" );
				}
			}
			var dup = ours.Entries.GroupBy( e => e.Name, StringComparer.OrdinalIgnoreCase ).Count( g => g.Count() > 1 );
			if ( dup > 0 ) t.Add( "nombres repetidos dentro de un IMG", rel, dup );
			fork.Dispose();
		}
		t.Print();
	}

	// ---------------------------------------------------------------- TXD

	static void Txd()
	{
		var t = new Tally();
		double msOurs = 0, msFork = 0, msForkMips = 0;

		foreach ( var (label, data) in All( ".txd", "models", "txd" ) )
		{
			t.Add( "archivos" );
			Ours.Txd.TxdFile ours = null;
			Fork.TxdFile fork = null;
			Exception eo = null, ef = null;

			msOurs += TimeIt( () => { try { ours = Ours.Txd.TxdFile.Parse( data ); } catch ( Exception e ) { eo = e; } } );
			msFork += TimeIt( () => { try { fork = new Fork.TxdFile( label, () => new MemoryStream( data, false ) ); } catch ( Exception e ) { ef = e; } } );

			if ( eo is not null ) t.Add( "error (nuestro)", $"{label}: {eo.GetType().Name} {eo.Message}" );
			if ( ef is not null ) t.Add( "error (fork)", $"{label}: {ef.GetType().Name} {ef.Message}" );
			if ( ours is null || fork is null ) continue;

			t.Add( "texturas (nuestro)", null, ours.Textures.Count );
			t.Add( "texturas (fork, sin repetidas por nombre)", null, fork.Textures.Count );
			if ( fork.UnsupportedPlatform != 0 ) t.Add( "fork: plataforma no soportada", label );

			var dups = ours.Textures.GroupBy( x => x.Name, StringComparer.OrdinalIgnoreCase ).Where( g => g.Count() > 1 ).ToList();
			foreach ( var g in dups ) t.Add( "nombre repetido en un TXD (el fork se queda con la más grande)", $"{label}:{g.Key}" );

			foreach ( var b in fork.Textures )
			{
				// el juego (RwTexDictionaryFindNamedTexture) se queda con la primera de la lista; el fork con la más ancha
				var a = ours.Textures.First( x => x.Name.Equals( b.Name, StringComparison.OrdinalIgnoreCase ) );
				if ( a.Width != b.Width || a.Height != b.Height ) { t.Add( "tamaño distinto", $"{label}:{b.Name}" ); continue; }
				if ( a.HasAlpha != b.HasAlpha ) t.Add( "HasAlpha distinto", $"{label}:{b.Name} {a.PixelFormat} nuestro={a.HasAlpha} fork={b.HasAlpha}" );

				if ( Fork.TxdFile.GetFormat( b ) == Sandbox.ImageFormat.None )
				{
					t.Add( $"fork: formato no soportado ({a.PixelFormat})", $"{label}:{b.Name}" );
					continue;
				}

				byte[][] mips = null;
				msForkMips += TimeIt( () => mips = fork.ReadMips( b ) );
				if ( mips.Length != a.LevelCount ) t.Add( "nº de mips distinto", $"{label}:{b.Name} {a.LevelCount} vs {mips.Length}" );

				bool same = true;
				for ( int i = 0; i < Math.Min( mips.Length, a.LevelCount ); i++ )
				{
					var ourBytes = a.IsPaletted ? ExpandPalette( a.Levels[i], a.Palette, a.PixelFormat == Ours.Txd.TxdPixelFormat.Pal4 ) : a.Levels[i];
					if ( !ourBytes.AsSpan().SequenceEqual( mips[i] ) ) same = false;
				}
				t.Add( same ? $"mips iguales ({a.PixelFormat})" : $"mips distintos ({a.PixelFormat})", same ? null : $"{label}:{b.Name}" );
			}
		}

		t.Print();
		Console.WriteLine( $"  tiempo de lectura: nuestro {msOurs / 1000:0.0} s (cabeceras + mips) · fork {msFork / 1000:0.0} s (cabeceras + hash) + {msForkMips / 1000:0.0} s (mips)" );
	}

	static byte[] ExpandPalette( byte[] indices, byte[] palette, bool pal4 )
	{
		// mismo criterio que el fork (un byte por índice): sirve para comparar PAL8; PAL4 no está en SA
		var rgba = new byte[indices.Length * 4];
		for ( int i = 0; i < indices.Length; i++ )
			Buffer.BlockCopy( palette, (indices[i] * 4) % palette.Length, rgba, i * 4, 4 );
		return rgba;
	}

	// ---------------------------------------------------------------- DFF

	static void Dff()
	{
		var t = new Tally();
		double msOurs = 0, msFork = 0;

		foreach ( var (label, data) in All( ".dff", "models" ) )
		{
			t.Add( "archivos" );
			Ours.Dff.DffFile ours = null;
			Fork.DffFile fork = null;
			Exception eo = null, ef = null;
			msOurs += TimeIt( () => { try { ours = Ours.Dff.DffFile.Parse( data ); } catch ( Exception e ) { eo = e; } } );
			msFork += TimeIt( () => { try { fork = new Fork.DffFile( new MemoryStream( data, false ) ); } catch ( Exception e ) { ef = e; } } );

			if ( eo is not null ) t.Add( "error (nuestro)", $"{label}: {eo.GetType().Name} {eo.Message}" );
			if ( ef is not null ) t.Add( "error (fork)", $"{label}: {ef.GetType().Name} {ef.Message}" );
			if ( ours is null || fork is null ) continue;

			// frames
			var ff = fork.FrameList.Frames;
			if ( ff.Length != ours.Frames.Count ) t.Add( "nº de frames distinto", label );
			else
			{
				for ( int i = 0; i < ff.Length; i++ )
				{
					if ( (ff[i].Name ?? "") != ours.Frames[i].Name ) { t.Add( "nombre de frame distinto", $"{label}: '{ours.Frames[i].Name}' vs '{ff[i].Name}'" ); break; }
					if ( ff[i].ParentIndex != ours.Frames[i].Parent || !Near( ff[i].Position.x, ours.Frames[i].Position.X ) ) { t.Add( "frame distinto (padre/posición)", label ); break; }
				}
			}

			// atómicos
			var fa = fork.Clump.Children.OfType<Fork.Atomic>().ToList();
			if ( fa.Count != ours.Atomics.Count ) t.Add( "nº de atómicos distinto", $"{label}: {ours.Atomics.Count} vs {fa.Count}" );
			else if ( fa.Where( ( a, i ) => a.FrameIndex != ours.Atomics[i].FrameIndex || a.GeometryIndex != ours.Atomics[i].GeometryIndex || (uint)a.Flags != ours.Atomics[i].Flags ).Any() )
				t.Add( "atómico distinto", label );
			else
			{
				for ( int i = 0; i < fa.Count; i++ )
				{
					var x = ours.Atomics[i];
					var y = fa[i];
					bool plug = x.PipelineId == y.PipelineId && x.MatFxEnabled == y.MatFxEnabled
						&& (x.RightToRender is null) == (y.RightToRender is null)
						&& (x.RightToRender is null || (x.RightToRender.Value.Plugin == y.RightToRender.PluginId && x.RightToRender.Value.Extra == y.RightToRender.Extra));
					t.Add( plug ? "plugins del atómico iguales (pipeline, MatFX, right to render)" : "plugins del atómico distintos", plug ? null : label );
					if ( x.PipelineId is not null ) t.Add( "atómicos con pipeline" );
				}
			}

			// regla del objeto del mapa (LoadAtomicFile): qué atómico gana, normal y _dam
			foreach ( var dam in new[] { false, true } )
			{
				var oa = ours.ObjectAtomic( dam );
				var fa2 = fork.ObjectAtomic( dam );
				bool same = (oa is null) == (fa2 is null) && (oa is null || oa.GeometryIndex == fa2.GeometryIndex);
				t.Add( same ? $"atómico del objeto igual ({(dam ? "_dam" : "normal")})" : $"atómico del objeto distinto ({(dam ? "_dam" : "normal")})", same ? null : label );
				var oe = ours.ObjectEffects( dam ).Count;
				var fe = fork.ObjectEffects( dam ).Count();
				if ( oe != fe ) t.Add( "efectos del objeto: cuenta distinta", $"{label} {oe} vs {fe}" );
			}
			var nd = ours.Frames.Select( f => Ours.Dff.DffFile.NameAndDamage( f.Name ) ).ToList();
			var fnd = fork.FrameList.Frames.Select( f => Fork.DffFile.NameAndDamage( f.Name ) ).ToList();
			if ( !nd.Select( n => (n.Name, n.Damaged) ).SequenceEqual( fnd.Select( n => (n.Name, n.Damaged) ) ) ) t.Add( "NameAndDamage distinto", label );

			bool col = (ours.CollisionData is null) == (fork.Collision is null) && (ours.CollisionData is null || ours.CollisionData.AsSpan().SequenceEqual( fork.Collision ));
			t.Add( col ? "colisión embebida igual" : "colisión embebida distinta", col ? null : label );
			if ( ours.CollisionData is not null ) t.Add( "DFF con colisión embebida" );
			if ( ours.HasUvAnimDictionary != (fork.UvAnimations is not null) ) t.Add( "diccionario de UV anim presente en uno solo", label );
			if ( ours.HasUvAnimDictionary ) t.Add( "DFF con diccionario de UV anim" );

			// geometrías
			var fg = fork.GeometryList.Geometries;
			if ( fg.Length != ours.Geometries.Count ) { t.Add( "nº de geometrías distinto", label ); continue; }

			for ( int g = 0; g < fg.Length; g++ )
			{
				var a = ours.Geometries[g];
				var b = fg[g];
				t.Add( "geometrías" );
				if ( b is null ) { t.Add( "fork: geometría nula", label ); continue; }
				if ( a.VertexCount != b.NumVertices ) { t.Add( "nº de vértices distinto", label ); continue; }
				if ( a.IsNative ) { t.Add( "geometría nativa (las dos sin vértices)" ); continue; }

				bool pos = a.Positions is null == b.Vertices is null && (a.Positions is null || a.Positions.Select( ( v, i ) => v.X == b.Vertices[i].x && v.Y == b.Vertices[i].y && v.Z == b.Vertices[i].z ).All( x => x ));
				if ( !pos ) t.Add( "posiciones distintas", label );

				bool nrm = a.Normals is null == b.Normals is null && (a.Normals is null || a.Normals.Select( ( v, i ) => v.X == b.Normals[i].x && v.Y == b.Normals[i].y && v.Z == b.Normals[i].z ).All( x => x ));
				if ( !nrm ) t.Add( "normales distintas", $"{label} nuestro={a.Normals is not null} fork={b.Normals is not null}" );

				bool pre = a.Prelit is null == b.VertexColors is null && (a.Prelit is null || a.Prelit.Select( ( c, i ) => c.R == b.VertexColors[i].r && c.G == b.VertexColors[i].g && c.B == b.VertexColors[i].b && c.A == b.VertexColors[i].a ).All( x => x ));
				if ( !pre ) t.Add( "prelight distinto", label );
				if ( a.Prelit is not null ) t.Add( "geometrías con prelight" );
				bool night = (a.NightColors is null) == (b.NightColors is null) && (a.NightColors is null || a.NightColors.Select( ( c, i ) => c.R == b.NightColors[i].r && c.G == b.NightColors[i].g && c.B == b.NightColors[i].b && c.A == b.NightColors[i].a ).All( x => x ));
				t.Add( night ? "colores de noche iguales" : "colores de noche distintos", night ? null : label );
				if ( a.NightColors is not null ) t.Add( "geometrías con colores de noche (extra vert colour)" );

				bool uv1 = a.TexCoords.Count == 0 ? b.TexCoords1 is null : b.TexCoords1 is not null && a.TexCoords[0].Select( ( v, i ) => BitConverter.SingleToInt32Bits( v.U ) == BitConverter.SingleToInt32Bits( b.TexCoords1[i].x ) && BitConverter.SingleToInt32Bits( v.V ) == BitConverter.SingleToInt32Bits( b.TexCoords1[i].y ) ).All( x => x );
				if ( !uv1 ) t.Add( "UV1 distinto", label );
				if ( a.TexCoords.Count > 1 ) t.Add( "geometrías con 2 juegos de UV", null );
				if ( (a.TexCoords.Count > 1) != (b.TexCoords2 is not null) ) t.Add( "UV2 presente en uno solo", label );

				// materiales
				var fm = b.Materials?.Materials ?? Array.Empty<Fork.MaterialInfo>();
				if ( fm.Length != a.Materials.Count ) t.Add( "nº de materiales distinto", label );
				else
				{
					for ( int m = 0; m < fm.Length; m++ )
					{
						var am = a.Materials[m];
						var bm = fm[m];
						if ( bm is null ) { t.Add( "fork: material nulo (instanciado)", label ); continue; }
						if ( am.Color.R != bm.Color.r || am.Color.G != bm.Color.g || am.Color.B != bm.Color.b || am.Color.A != bm.Color.a ) t.Add( "color de material distinto", label );
						if ( am.Ambient != bm.SurfaceAmbient || am.Specular != bm.SurfaceSpecular || am.Diffuse != bm.SurfaceDiffuse ) t.Add( "propiedades de superficie distintas", label );
						if ( (am.Texture?.Name ?? "") != (bm.Texture?.Name ?? "") ) t.Add( "textura de material distinta", $"{label}: '{am.Texture?.Name}' vs '{bm.Texture?.Name}'" );
						if ( !MaterialExtras( am, bm, t ) ) t.Add( "extras del material distintos", label );
					}
				}

				// bin mesh
				var splits = b.Splits;
				if ( (a.BinMesh is null) != (splits is null) ) t.Add( "bin mesh presente en uno solo", label );
				else if ( a.BinMesh is not null )
				{
					bool same = a.BinMesh.Splits.Count == splits.MaterialSplits.Length
						&& a.BinMesh.Splits.Select( ( s, i ) => s.Material == splits.MaterialSplits[i].MaterialIndex && s.Indices.AsSpan().SequenceEqual( splits.MaterialSplits[i].FaceIndices ) ).All( x => x );
					if ( !same ) t.Add( "bin mesh distinto", label );
				}

				if ( a.HasSkin != (b.Skin is not null) ) t.Add( "skin presente en uno solo", label );
				if ( a.HasBreakable != (b.Breakable is not null) ) t.Add( "Breakable presente en uno solo", label );
				else if ( a.HasBreakable )
				{
					bool same = BreakableSame( a.ReadBreakable(), b.Breakable );
					t.Add( same ? "Breakable igual" : "Breakable distinto", same ? null : label );
					t.Add( "geometrías con Breakable" );
				}

				// 2DFX (todos los tipos)
				var oe2 = a.Effects2d;
				var fe2 = b.Effects2D.ToList();
				if ( oe2.Count > 0 ) t.Add( "efectos 2DFX (todos los tipos, nuestro)", null, oe2.Count );
				t.Add( "efectos 2DFX (fork)", null, fe2.Count );
				if ( oe2.Count != fe2.Count ) { t.Add( "2DFX: cuenta distinta", $"{label} {oe2.Count} vs {fe2.Count}" ); continue; }
				for ( int i = 0; i < oe2.Count; i++ )
				{
					bool same = Effect2dSame( oe2[i], fe2[i] );
					t.Add( same ? $"2DFX igual ({oe2[i].Type})" : $"2DFX distinto ({oe2[i].Type})", same ? null : label );
				}
				var fl = b.Extensions.OfType<Fork.Effect2DList>().SelectMany( e => e.Lights ).ToList();
				if ( fl.Count != oe2.Count( e => e.Light is not null ) ) t.Add( "luces 2DFX: cuenta distinta", label );
			}
		}

		t.Print();
		Console.WriteLine( $"  tiempo de lectura: nuestro {msOurs / 1000:0.0} s · fork {msFork / 1000:0.0} s" );
	}

	static bool C32( Ours.Dff.RwRgba a, Color32 b ) => a.R == b.r && a.G == b.g && a.B == b.b && a.A == b.a;
	static bool V3( Ours.Dff.RwV3 a, Vector3 b ) => a.X == b.x && a.Y == b.y && a.Z == b.z;
	static bool Tex( Ours.Dff.DffTexture a, Fork.TextureInfo b ) =>
		(a is null) == (b is null) && (a is null || (a.Name == (b.Name ?? "") && a.Mask == (b.MaskName ?? "") && a.FilterAddressing == b.FilterAddressing));

	/// <summary>MatFX, reflexión SA, especular SA y nombres de UV anim de un material.</summary>
	static bool MaterialExtras( Ours.Dff.DffMaterial a, Fork.MaterialInfo b, Tally t )
	{
		bool ok = true;
		var fx = b.MatFx;
		if ( a.MatFxEffects.Count > 0 || a.MatFxType != 0 || fx is not null )
		{
			t.Add( "materiales con MatFX" );
			if ( fx is null || fx.Type != a.MatFxType || fx.Effects.Count != a.MatFxEffects.Count ) ok = false;
			else
				for ( int k = 0; k < fx.Effects.Count; k++ )
				{
					var x = a.MatFxEffects[k];
					var y = fx.Effects[k];
					if ( x.Type != y.Type || x.Coefficient != y.Coefficient || x.FrameBufferAlpha != y.FrameBufferAlpha || x.SrcBlend != y.SrcBlend || x.DstBlend != y.DstBlend
						|| !Tex( x.Texture, y.Texture ) || !Tex( x.BumpTexture, y.BumpTexture ) ) ok = false;
				}
		}
		if ( (a.Reflection is null) != (b.Reflection is null) ) ok = false;
		else if ( a.Reflection is not null )
		{
			t.Add( "materiales con reflexión SA" );
			var x = a.Reflection; var y = b.Reflection;
			if ( x.ScaleX != y.ScaleX || x.ScaleY != y.ScaleY || x.OffsetX != y.OffsetX || x.OffsetY != y.OffsetY || x.Intensity != y.Intensity ) ok = false;
		}
		if ( (a.SpecularMap is null) != (b.Specular is null) ) ok = false;
		else if ( a.SpecularMap is not null )
		{
			t.Add( "materiales con especular SA" );
			if ( a.SpecularMap.Level != b.Specular.Level || a.SpecularMap.Texture != b.Specular.Texture ) ok = false;
		}
		var ua = b.UvAnimations.ToList();
		if ( a.UvAnimations.Count > 0 ) t.Add( "materiales con UV anim" );
		if ( !a.UvAnimations.SequenceEqual( ua ) ) ok = false;
		return ok;
	}

	static bool BreakableSame( Ours.Dff.DffBreakable a, Fork.Breakable b )
	{
		if ( a is null || b is null ) return a is null && b is null;
		return a.PositionRule == b.PositionRule
			&& a.Positions.Length == b.Positions.Length && a.Positions.Select( ( p, i ) => V3( p, b.Positions[i] ) ).All( x => x )
			&& a.TexCoords.Length == b.TexCoords.Length && a.TexCoords.Select( ( p, i ) => p.U == b.TexCoords[i].x && p.V == b.TexCoords[i].y ).All( x => x )
			&& a.Colors.Length == b.Colors.Length && a.Colors.Select( ( p, i ) => C32( p, b.Colors[i] ) ).All( x => x )
			&& a.Triangles.Length == b.Triangles.Length && a.Triangles.Select( ( p, i ) => p.V0 == b.Triangles[i].A && p.V1 == b.Triangles[i].B && p.V2 == b.Triangles[i].C && p.Material == b.Triangles[i].Material ).All( x => x )
			&& a.Materials.Length == b.Materials.Length && a.Materials.Select( ( p, i ) => p.Texture == b.Materials[i].Texture && p.Mask == b.Materials[i].Mask && p.R == b.Materials[i].R && p.G == b.Materials[i].G && p.B == b.Materials[i].B ).All( x => x );
	}

	static bool Effect2dSame( Ours.Dff.Dff2dEffect a, Fork.Effect2D b )
	{
		if ( (int)a.Type != (int)b.Type || !V3( a.Position, b.Position ) || !a.Data.AsSpan().SequenceEqual( b.Data ) ) return false;
		if ( (a.Light is null) != (b.Light is null) ) return false;
		if ( a.Light is { } x )
		{
			var y = b.Light.Value;
			if ( x.Color.R != y.Color.r || x.Color.G != y.Color.g || x.Color.B != y.Color.b || x.CoronaFarClip != y.Distance || x.PointLightRange != y.Range || x.CoronaSize != y.Size || x.ShadowSize != y.ShadowSize
				|| x.CoronaFlashType != y.LightType || x.CoronaTexture != y.Corona || x.ShadowTexture != y.Shadow || x.CoronaEnableReflection != y.CoronaReflection
				|| x.CoronaFlareType != y.FlareType || x.ShadowColorMultiplier != y.ShadowColorMultiplier || x.ShadowZDistance != y.ShadowZDistance || x.Flags != y.Flags
				|| x.OffsetX != (int)y.Offset.x || x.OffsetY != (int)y.Offset.y || x.OffsetZ != (int)y.Offset.z ) return false;
		}
		if ( a.ParticleName != b.ParticleName ) return false;
		if ( (a.EnEx is null) != (b.EntryExit is null) ) return false;
		if ( a.EnEx is { } e )
		{
			var f = b.EntryExit.Value;
			if ( e.EnterAngle != f.EnterAngle || e.RadiusX != f.RadiusX || e.RadiusY != f.RadiusY || !V3( e.ExitPosition, f.ExitPosition ) || e.ExitAngle != f.ExitAngle
				|| e.InteriorId != f.InteriorId || e.Flags1 != f.Flags1 || e.SkyColor != f.SkyColor || e.InteriorName != f.InteriorName
				|| e.TimeOn != f.TimeOn || e.TimeOff != f.TimeOff || e.Flags2 != f.Flags2 ) return false;
		}
		if ( (a.RoadSign is null) != (b.RoadSign is null) ) return false;
		if ( a.RoadSign is { } r )
		{
			var q = b.RoadSign.Value;
			if ( r.SizeX != q.SizeX || r.SizeY != q.SizeY || !V3( r.Rotation, q.Rotation ) || r.Flags != q.Flags || !r.Lines.SequenceEqual( q.Lines ) ) return false;
		}
		if ( (a.PedAttractor is null) != (b.PedAttractor is null) ) return false;
		if ( a.PedAttractor is { } p )
		{
			var q = b.PedAttractor.Value;
			if ( p.AttractorType != q.AttractorType || !V3( p.QueueDirection, q.QueueDirection ) || !V3( p.UseDirection, q.UseDirection ) || !V3( p.ForwardDirection, q.ForwardDirection )
				|| p.ScriptName != q.ScriptName || p.PedExistingProbability != q.PedExistingProbability || p.Unknown1 != q.Unknown || p.Flags != q.Flags ) return false;
		}
		if ( (a.Escalator is null) != (b.Escalator is null) ) return false;
		if ( a.Escalator is { } s )
		{
			var q = b.Escalator.Value;
			if ( !V3( s.Bottom, q.Bottom ) || !V3( s.Top, q.Top ) || !V3( s.End, q.End ) || s.GoesUp != q.GoesUp ) return false;
		}
		if ( a.Type == Ours.Dff.Dff2dEffectType.CoverPoint && (a.CoverDirection.U != b.CoverDirection?.x || a.CoverDirection.V != b.CoverDirection?.y || a.CoverUsage != b.CoverUsage) ) return false;
		if ( a.Type == Ours.Dff.Dff2dEffectType.TriggerPoint && a.TriggerId != b.TriggerId ) return false;
		return true;
	}

	// ---------------------------------------------------------------- COL

	static void Col()
	{
		var t = new Tally();
		double msOurs = 0, msFork = 0;

		foreach ( var (label, data) in All( ".col", "models", "data" ) )
		{
			t.Add( "archivos" );
			List<Ours.Col.ColModel> ours = null;
			List<Fork.ColModel> fork = null;
			Exception eo = null, ef = null;
			msOurs += TimeIt( () => { try { ours = Ours.Col.ColFile.Parse( data ); } catch ( Exception e ) { eo = e; } } );
			msFork += TimeIt( () => { try { fork = Fork.ColFile.Read( new MemoryStream( data, false ) ); } catch ( Exception e ) { ef = e; } } );

			if ( eo is not null ) t.Add( "error (nuestro)", $"{label}: {eo.GetType().Name} {eo.Message}" );
			if ( ef is not null ) t.Add( "error (fork)", $"{label}: {ef.GetType().Name} {ef.Message}" );
			if ( ours is null || fork is null ) continue;

			t.Add( "modelos (nuestro)", null, ours.Count );
			t.Add( "modelos (fork)", null, fork.Count );
			if ( ours.Count != fork.Count ) { t.Add( "nº de modelos distinto", $"{label}: {ours.Count} vs {fork.Count}" ); continue; }

			for ( int i = 0; i < ours.Count; i++ )
			{
				var a = ours[i];
				var b = fork[i];
				t.Add( $"modelos {a.Version}" );
				if ( a.Name != b.ModelName ) t.Add( "nombre distinto", $"{label}: {a.Name} vs {b.ModelName}" );

				bool sph = a.Spheres.Length == b.Spheres.Length && a.Spheres.Select( ( s, k ) => s.Radius == b.Spheres[k].Radius && s.Center.X == b.Spheres[k].Center.x && s.Surface.Material == b.Spheres[k].Surface.Material ).All( x => x );
				bool box = a.Boxes.Length == b.Boxes.Length && a.Boxes.Select( ( s, k ) => s.Min.X == b.Boxes[k].Min.x && s.Max.Z == b.Boxes[k].Max.z && s.Surface.Material == b.Boxes[k].Surface.Material ).All( x => x );
				bool tri = a.Triangles.Length == b.MeshFaces.Length && a.Triangles.Select( ( f, k ) => f.A == b.MeshFaces[k].A && f.B == b.MeshFaces[k].B && f.C == b.MeshFaces[k].C && f.Material == b.MeshFaces[k].Surface.Material && f.Light == b.MeshFaces[k].Surface.Light ).All( x => x );
				int used = b.MeshVertices.Length;
				bool vtx = a.Vertices.Length >= used && b.MeshVertices.Select( ( v, k ) => v.x == a.Vertices[k].X && v.y == a.Vertices[k].Y && v.z == a.Vertices[k].Z ).All( x => x );

				t.Add( sph ? "esferas iguales" : "esferas distintas", sph ? null : $"{label}:{a.Name}" );
				t.Add( box ? "cajas iguales" : "cajas distintas", box ? null : $"{label}:{a.Name}" );
				t.Add( tri ? "caras iguales" : "caras distintas", tri ? null : $"{label}:{a.Name} {a.Triangles.Length} vs {b.MeshFaces.Length}" );
				t.Add( vtx ? "vértices iguales" : "vértices distintos", vtx ? null : $"{label}:{a.Name} {a.Vertices.Length} vs {used}" );

				bool meta = (int)a.Version == b.Version && a.ModelId == b.ModelId && a.Flags == b.Flags && a.LineCount == b.LineCount
					&& V3( a.BoundsMin, b.Bounds.Min ) && V3( a.BoundsMax, b.Bounds.Max ) && V3( a.BoundsSphere.Center, b.Bounds.Center ) && a.BoundsSphere.Radius == b.Bounds.Radius;
				t.Add( meta ? "versión, id, flags y límites iguales" : "versión, id, flags o límites distintos", meta ? null : $"{label}:{a.Name}" );

				bool fg = a.FaceGroups.Length == b.FaceGroups.Length && a.FaceGroups.Select( ( g, k ) => V3( g.Min, b.FaceGroups[k].Min ) && V3( g.Max, b.FaceGroups[k].Max ) && g.First == b.FaceGroups[k].First && g.Last == b.FaceGroups[k].Last ).All( x => x );
				t.Add( fg ? "grupos de caras iguales" : "grupos de caras distintos", fg ? null : $"{label}:{a.Name}" );
				if ( a.FaceGroups.Length > 0 ) t.Add( "modelos con grupos de caras" );

				bool sh = a.ShadowVertices.Length == b.ShadowVertices.Length && a.ShadowVertices.Select( ( v, k ) => V3( v, b.ShadowVertices[k] ) ).All( x => x )
					&& a.ShadowTriangles.Length == b.ShadowFaces.Length && a.ShadowTriangles.Select( ( f, k ) => f.A == b.ShadowFaces[k].A && f.B == b.ShadowFaces[k].B && f.C == b.ShadowFaces[k].C && f.Material == b.ShadowFaces[k].Surface.Material && f.Light == b.ShadowFaces[k].Surface.Light ).All( x => x );
				t.Add( sh ? "malla de sombra igual" : "malla de sombra distinta", sh ? null : $"{label}:{a.Name}" );
				if ( a.ShadowTriangles.Length > 0 ) t.Add( "modelos con malla de sombra" );
			}

			// cabeceras y límites sin leer el modelo (ScanHeaders / ReadBounds)
			try
			{
				var oh = Ours.Col.ColFile.ScanHeaders( data );
				var fh = Fork.ColFile.ScanHeaders( new MemoryStream( data, false ) );
				bool hs = oh.Count == fh.Count && oh.Select( ( h, k ) => h.Name == fh[k].Name && h.ModelId == fh[k].ModelId && (int)h.Version == fh[k].Version && h.Offset == fh[k].Offset && h.Size == fh[k].Size ).All( x => x );
				t.Add( hs ? "ScanHeaders igual" : "ScanHeaders distinto", hs ? null : label );
				for ( int i = 0; hs && i < oh.Count; i++ )
				{
					var ob = Ours.Col.ColFile.ReadBounds( data, (int)oh[i].Offset );
					var fb = Fork.ColFile.ReadBounds( new MemoryStream( data, false ), fh[i].Offset );
					bool bs = (ob is null) == (fb is null) && (ob is null || (V3( ob.Value.Min, fb.Value.Min ) && V3( ob.Value.Max, fb.Value.Max ) && V3( ob.Value.Sphere.Center, fb.Value.Center ) && ob.Value.Sphere.Radius == fb.Value.Radius));
					t.Add( bs ? "ReadBounds igual" : "ReadBounds distinto", bs ? null : $"{label}:{oh[i].Name}" );
				}
			}
			catch ( Exception e ) { t.Add( "error en ScanHeaders/ReadBounds", $"{label}: {e.GetType().Name} {e.Message}" ); }
		}

		t.Print();
		Console.WriteLine( $"  tiempo de lectura: nuestro {msOurs / 1000:0.0} s · fork {msFork / 1000:0.0} s" );
	}

	// ---------------------------------------------------------------- IFP (solo el fork tiene lector)

	static void Ifp()
	{
		var t = new Tally();
		foreach ( var (label, data) in All( ".ifp", "anim" ) )
		{
			t.Add( "archivos" );
			try
			{
				var clips = Fork.AnimationPackage.Read( new MemoryStream( data, false ) );
				t.Add( "clips", null, clips.Count );
				t.Add( "pistas", null, clips.Sum( c => c.Tracks.Length ) );
			}
			catch ( Exception e ) { t.Add( "error (fork)", $"{label}: {e.GetType().Name} {e.Message}" ); }
		}
		t.Print();
	}
}
