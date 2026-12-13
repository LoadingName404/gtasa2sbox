using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;
using GtaSa.Formats.Txd;

/// <summary>
/// render-survey (tarea 02f): lo que el shader del mundo necesita saber de los datos. Flags de render del IDE, flags de
/// geometría (prelight, noche, luz, modular), color y surface props de los materiales, MatFX/reflexión, alfa de vértice y
/// el alfa real de las texturas que usan los modelos del mapa (cuánto alfa intermedio tienen), separado por tipo de
/// objeto (normal, DrawLast, aditivo).
/// </summary>
static class RenderCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	sealed class Counter
	{
		readonly SortedDictionary<string, int> _c = new( StringComparer.Ordinal );
		public void Add( string k, int n = 1 ) => _c[k] = _c.TryGetValue( k, out var v ) ? v + n : n;
		public void Print( string title )
		{
			Console.WriteLine( title );
			foreach ( var (k, v) in _c ) Console.WriteLine( $"  {k,-58} {v,8:N0}" );
		}
	}

	/// <summary>render-survey [carpeta del juego] [--ejemplos]</summary>
	public static int Survey( string[] a )
	{
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) ) ?? DefaultGameDir;
		var examples = a.Contains( "--ejemplos" );
		using var files = new DiskGameFiles( dir );
		var map = MapData.Load( files );

		var flags = new Counter();
		var geo = new Counter();
		var mats = new Counter();
		var alpha = new Counter();
		var ex = new Dictionary<string, List<string>>();
		void Example( string k, string v ) { if ( !ex.TryGetValue( k, out var l ) ) ex[k] = l = new(); if ( l.Count < 12 ) l.Add( v ); }

		// instancias por flag
		var instFlags = new Counter();
		foreach ( var inst in map.Instances )
		{
			if ( inst.Def == null ) continue;
			foreach ( IdeFlags f in Enum.GetValues( typeof( IdeFlags ) ) )
				if ( inst.Def.Has( f ) ) instFlags.Add( f.ToString() );
			instFlags.Add( "(total)" );
		}

		var txdCache = new Dictionary<string, TxdFile>( StringComparer.OrdinalIgnoreCase );
		TxdFile Txd( string name )
		{
			if ( txdCache.TryGetValue( name, out var t ) ) return t;
			var bytes = files.ReadImgEntry( name + ".txd" );
			try { t = bytes == null ? null : TxdFile.Parse( bytes ); } catch ( InvalidDataException ) { t = null; }
			return txdCache[name] = t;
		}
		TxdTexture FindTex( string txd, string tex )
		{
			for ( var depth = 0; txd != null && depth < 8; depth++ )
			{
				var t = Txd( txd )?.Find( tex );
				if ( t != null ) return t;
				txd = map.TxdParents.TryGetValue( txd, out var p ) ? p : null;
			}
			return null;
		}
		var alphaCache = new Dictionary<TxdTexture, int[]>();
		int[] Histogram( TxdTexture t )
		{
			if ( alphaCache.TryGetValue( t, out var h ) ) return h;
			h = new int[5];
			var bgra = t.DecodeBgra( 0 );
			for ( var i = 3; i < bgra.Length; i += 4 )
			{
				var v = bgra[i];
				h[v == 0 ? 0 : v < 100 ? 1 : v < 140 ? 2 : v < 255 ? 3 : 4]++;
			}
			return alphaCache[t] = h;
		}

		var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var def in map.Objects.Values.OrderBy( d => d.Id ) )
		{
			if ( !seen.Add( def.Model ) ) continue;
			foreach ( IdeFlags f in Enum.GetValues( typeof( IdeFlags ) ) )
				if ( def.Has( f ) ) flags.Add( f.ToString() );
			flags.Add( $"(total {def.Kind})" );
			var known = (uint)(IdeFlags.IsRoad | IdeFlags.DrawLast | IdeFlags.Additive | IdeFlags.AnimSomething | IdeFlags.NoZBufferWrite | IdeFlags.DontReceiveShadows
				| IdeFlags.GlassType1 | IdeFlags.GlassType2 | IdeFlags.GarageDoor | IdeFlags.Damageable | IdeFlags.Tree | IdeFlags.Palm
				| IdeFlags.DoesNotCollideWithFlyer | IdeFlags.Tag | IdeFlags.DisableBackfaceCulling | IdeFlags.BreakableStatue);
			if ( (def.FlagBits & ~known) != 0 ) flags.Add( $"bits desconocidos 0x{def.FlagBits & ~known:x}" );
			if ( def.Has( IdeFlags.DrawLast ) && def.Has( IdeFlags.Additive ) ) flags.Add( "DrawLast+Additive" );
			if ( def.Has( IdeFlags.DrawLast ) && def.Has( IdeFlags.NoZBufferWrite ) ) flags.Add( "DrawLast+NoZBufferWrite" );
			if ( def.Has( IdeFlags.Additive ) && def.Has( IdeFlags.NoZBufferWrite ) ) flags.Add( "Additive+NoZBufferWrite" );

			var kind = def.Has( IdeFlags.Additive ) ? "aditivo" : def.Has( IdeFlags.DrawLast ) ? "drawlast" : "normal";
			if ( def.Has( IdeFlags.NoZBufferWrite ) ) Example( "NoZBufferWrite", def.Model );
			if ( def.Has( IdeFlags.Additive ) ) Example( "Additive", def.Model );

			var bytes = files.ReadImgEntry( def.Model + ".dff" );
			if ( bytes == null ) { geo.Add( "sin DFF" ); continue; }
			DffFile dff;
			try { dff = DffFile.Parse( bytes ); } catch ( InvalidDataException ) { geo.Add( "DFF con error" ); continue; }
			var at = dff.ObjectAtomic();
			if ( at == null ) { geo.Add( "sin atómico" ); continue; }
			var g = dff.Geometries[at.GeometryIndex];
			geo.Add( "(geometrías)" );
			geo.Add( $"prelit={g.Prelit != null} noche={g.NightColors != null} light={(g.Flags & DffGeometryFlags.Light) != 0} normales={g.Normals != null}" );
			if ( g.ModulateMaterialColor ) geo.Add( "modulate" );
			if ( at.PipelineId is uint pid ) geo.Add( $"pipeline 0x{pid:x8}" );
			if ( g.Prelit != null && g.Prelit.Any( c => c.A < 255 ) ) { geo.Add( $"alfa de vértice día < 255 ({kind})" ); Example( $"vertex alpha {kind}", def.Model ); }
			if ( g.NightColors != null && g.NightColors.Any( c => c.A < 255 ) ) geo.Add( $"alfa de vértice noche < 255 ({kind})" );
			if ( g.Prelit != null && g.NightColors != null )
			{
				var diff = g.NightColors.Zip( g.Prelit ).Count( p => p.First.A != p.Second.A );
				if ( diff > 0 ) geo.Add( "alfa noche distinto del de día" );
			}
			if ( g.TexCoords.Count > 1 ) geo.Add( "2 juegos UV" );

			foreach ( var m in g.Materials )
			{
				mats.Add( "(materiales)" );
				var c = g.ModulateMaterialColor ? m.Color : new RwRgba( 255, 255, 255, 255 );
				if ( c.A < 255 ) { mats.Add( $"color alfa < 255 ({kind})" ); Example( $"matcolor alpha {kind}", $"{def.Model}:{c.A}" ); }
				if ( c.R != 255 || c.G != 255 || c.B != 255 ) mats.Add( "color rgb ≠ blanco (modulado)" );
				mats.Add( $"ambient={m.Ambient:0.###} diffuse={m.Diffuse:0.###}" );
				if ( m.MatFxType != 0 ) { mats.Add( $"matfx {m.MatFxType}" ); Example( $"matfx {m.MatFxType}", def.Model ); }
				if ( m.Reflection != null ) mats.Add( "reflexión SA" );
				if ( m.SpecularMap != null ) mats.Add( "especular SA" );
				if ( m.UvAnimations.Count > 0 ) { mats.Add( "uv anim" ); Example( "uv anim", def.Model ); }
				if ( m.Texture == null ) { mats.Add( "sin textura" ); continue; }
				var tex = FindTex( def.Txd, m.Texture.Name );
				if ( tex == null ) { mats.Add( "textura no encontrada (IDE + txdp)" ); continue; }
				if ( !tex.HasAlpha ) { alpha.Add( $"{kind}: textura sin alfa" ); continue; }
				var h = Histogram( tex );
				var total = (float)h.Sum();
				var mid = (h[1] + h[2] + h[3]) / total;
				var cls = h[4] == h.Sum() ? "alfa declarado pero todo 255"
					: mid < 0.02f ? "binaria (<2 % intermedio)"
					: mid < 0.15f ? "bordes (2–15 % intermedio)"
					: "semitransparente (>15 % intermedio)";
				alpha.Add( $"{kind}: {cls}" );
				if ( cls.StartsWith( "semi" ) ) Example( $"semi {kind}", $"{def.Model}/{m.Texture.Name} [{string.Join( ",", h.Select( x => (int)(100 * x / total) ) )}]" );
				// lo que el alpha test del juego (ref 140 normal, 100 drawlast) se come de lo intermedio
				var refv = kind == "normal" ? 140 : kind == "drawlast" ? 100 : 0;
				var lost = refv == 140 ? (h[1] + h[2]) / total : refv == 100 ? h[1] / total : 0;
				if ( lost > 0.15f ) alpha.Add( $"{kind}: >15 % de texeles intermedios bajo la ref {refv}" );
			}
		}

		flags.Print( "Flags del IDE (modelos únicos):" );
		instFlags.Print( "Flags del IDE (instancias del mapa):" );
		geo.Print( "Geometría del atómico de objeto:" );
		mats.Print( "Materiales:" );
		alpha.Print( "Alfa de las texturas (IDE + txdp; 0 / 1–99 / 100–139 / 140–254 / 255):" );
		if ( examples )
			foreach ( var (k, l) in ex.OrderBy( e => e.Key ) ) Console.WriteLine( $"  ej. {k}: {string.Join( " ", l )}" );
		return 0;
	}
}
