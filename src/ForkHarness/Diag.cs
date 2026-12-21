using System;
using System.IO;
using System.Linq;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	/// <summary>diag-dff nombre.dff: muestra lado a lado lo que cada lector sacó de un DFF (para depurar diferencias).</summary>
	static void DiagDff( string name )
	{
		var data = All( ".dff", "models" ).First( e => e.Label.EndsWith( ":" + name, StringComparison.OrdinalIgnoreCase ) || e.Label.EndsWith( "/" + name, StringComparison.OrdinalIgnoreCase ) ).Data;
		var o = Ours.Dff.DffFile.Parse( data );
		var f = new Fork.DffFile( new MemoryStream( data, false ) );
		var fa = f.Clump.Children.OfType<Fork.Atomic>().ToList();
		for ( int i = 0; i < o.Atomics.Count; i++ )
			Console.WriteLine( $"atómico {i}: nuestro pipe={o.Atomics[i].PipelineId:x} fx={o.Atomics[i].MatFxEnabled} rtr={o.Atomics[i].RightToRender}  fork pipe={fa[i].PipelineId:x} fx={fa[i].MatFxEnabled} rtr={fa[i].RightToRender?.PluginId:x}/{fa[i].RightToRender?.Extra:x}  ext={string.Join( ",", fa[i].Extensions.Select( e => e.GetType().Name ) )}" );
		for ( int g = 0; g < o.Geometries.Count; g++ )
		{
			var a = o.Geometries[g];
			var b = f.GeometryList.Geometries[g];
			for ( int m = 0; m < a.Materials.Count; m++ )
			{
				var am = a.Materials[m];
				var bm = b.Materials.Materials[m];
				Console.WriteLine( $"geom {g} mat {m}: nuestro fxType={am.MatFxType} fx={am.MatFxEffects.Count} refl={am.Reflection is not null} spec={am.SpecularMap is not null} uv={am.UvAnimations.Count} | fork fxType={bm.MatFx?.Type} fx={bm.MatFx?.Effects.Count} refl={bm.Reflection is not null} spec={bm.Specular is not null} uv={bm.UvAnimations.Count()} ext={string.Join( ",", bm.Extensions.Select( e => e.GetType().Name ) )}" );
				foreach ( var e in am.MatFxEffects ) Console.WriteLine( $"    nuestro fx type={e.Type} coef={e.Coefficient} fba={e.FrameBufferAlpha} src={e.SrcBlend} dst={e.DstBlend} tex={e.Texture?.Name}/{e.Texture?.Mask}/{e.Texture?.FilterAddressing:x} bump={e.BumpTexture?.Name}" );
				foreach ( var e in bm.MatFx?.Effects ?? new() ) Console.WriteLine( $"    fork   fx type={e.Type} coef={e.Coefficient} fba={e.FrameBufferAlpha} src={e.SrcBlend} dst={e.DstBlend} tex={e.Texture?.Name}/{e.Texture?.MaskName}/{e.Texture?.FilterAddressing:x} bump={e.BumpTexture?.Name}" );
			}
			foreach ( var (x, y) in a.Effects2d.Zip( b.Effects2D ) )
				if ( x.Light is { } l )
					Console.WriteLine( $"  campos: color={C32( l.Color, y.Light.Value.Color )} far={l.CoronaFarClip == y.Light.Value.Distance} rng={l.PointLightRange == y.Light.Value.Range} size={l.CoronaSize == y.Light.Value.Size} shsize={l.ShadowSize == y.Light.Value.ShadowSize} type={l.CoronaFlashType == y.Light.Value.LightType} data={x.Data.AsSpan().SequenceEqual( y.Data )} pos={V3( x.Position, y.Position )} ptype={(int)x.Type == (int)y.Type} pname={x.ParticleName == y.ParticleName}\n2dfx luz: nuestro corona={l.CoronaTexture} sh={l.ShadowTexture} fl={l.Flags:x} off={l.OffsetX},{l.OffsetY},{l.OffsetZ} refl={l.CoronaEnableReflection} flare={l.CoronaFlareType} smul={l.ShadowColorMultiplier} sz={l.ShadowZDistance} | fork corona={y.Light?.Corona} sh={y.Light?.Shadow} fl={y.Light?.Flags:x} off={y.Light?.Offset} refl={y.Light?.CoronaReflection} flare={y.Light?.FlareType} smul={y.Light?.ShadowColorMultiplier} sz={y.Light?.ShadowZDistance} len={x.Data.Length}" );
		}
	}
}

public static partial class Program
{
	static void DiagCol( string file, string model )
	{
		var data = All( ".col", "models", "data" ).First( e => e.Label.EndsWith( file, StringComparison.OrdinalIgnoreCase ) ).Data;
		var o = Ours.Col.ColFile.Parse( data ).First( m => m.Name.Equals( model, StringComparison.OrdinalIgnoreCase ) );
		var f = Fork.ColFile.Read( new MemoryStream( data, false ) ).First( m => m.ModelName.Equals( model, StringComparison.OrdinalIgnoreCase ) );
		Console.WriteLine( $"nuestro v={o.Version} id={o.ModelId} flags={o.Flags:x} lines={o.LineCount} min={o.BoundsMin.X},{o.BoundsMin.Y},{o.BoundsMin.Z} max={o.BoundsMax.X},{o.BoundsMax.Y},{o.BoundsMax.Z} sph={o.BoundsSphere.Center.X},{o.BoundsSphere.Center.Y},{o.BoundsSphere.Center.Z} r={o.BoundsSphere.Radius}" );
		Console.WriteLine( $"fork    v={f.Version} id={f.ModelId} flags={f.Flags:x} lines={f.LineCount} min={f.Bounds.Min} max={f.Bounds.Max} sph={f.Bounds.Center} r={f.Bounds.Radius}" );
	}
}

public static partial class Program
{
	/// <summary>
	/// diag-iii-vc: III y VC no están instalados, así que se prueba con texto sintético que la parte de esos juegos de los lectores
	/// sigue igual (objs de 5 y 6 campos, tobj, instancias, LOD por nombre sin enlaces ni streams filtrados).
	/// </summary>
	static void DiagIiiVc()
	{
		foreach ( var game in new[] { Fork.GameVersion.III, Fork.GameVersion.ViceCity } )
		{
			var ide = "objs\n1, house, hou, 1, 120, 0\n2, lod_house, hou, 1, 300, 0\n3, tree, trs, 5, 0\nend\ntobj\n4, neon, trs, 1, 90, 0, 20, 6\nend\n";
			var c = Fork.ItemDefinitions.Read( new MemoryStream( System.Text.Encoding.ASCII.GetBytes( ide ) ), game );
			Console.WriteLine( $"{game}: {c.Definitions.Count} definiciones: " + string.Join( "; ", c.Definitions.Select( d => $"{d.Id} {d.Model} dist {d.DrawDistance} [{string.Join( ",", d.DrawDistances )}] flags {(int)d.Flags} {d.Kind}" ) ) );
			var tail = game == Fork.GameVersion.III ? "0, 0, 0, 1, 1, 1, 0, 0, 0, 1" : "0, 0, 0, 0, 1, 1, 1, 0, 0, 0, 1";
			var ipl = $"inst\n1, house, {tail}\n2, lod_house, {tail}\nend\n";
			var text = new List<(string, List<Fork.ItemInstance>)> { ("a", Fork.ItemPlacements.Read( new MemoryStream( System.Text.Encoding.ASCII.GetBytes( ipl ) ), game )) };
			var streams = new List<(string, List<Fork.ItemInstance>)> { ("b_stream0", Fork.ItemPlacements.Read( new MemoryStream( System.Text.Encoding.ASCII.GetBytes( ipl ) ), game )) };
			var m = Fork.MapInstances.Build( game, text, streams, id => id == 2 );
			Console.WriteLine( $"{game}: {m.Instances.Count} instancias ({m.Ipls.Count} IPL, orden {string.Join( ",", m.Ipls.Select( i => i.Name ) )}), LOD por nombre: {m.Instances.Count( i => i.IsLod )}, enlazadas {m.LinkedLods.Count}, streams sin cargar {m.UnreferencedStreams.Count}" );
		}
	}
}
