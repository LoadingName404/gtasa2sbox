using System;

namespace GtaSa.Formats.Txd;

/// <summary>
/// Decodificadores DXT1/3/5 (BC1/2/3) a BGRA8888. Se usan para el volcado a PNG y para DXT2/4 (alfa premultiplicado);
/// el mount sube DXT1/3/5 tal cual a la GPU. Soportan tamaños que no son múltiplo de 4 (recortan el bloque).
/// </summary>
static class Dxt
{
	public static void DecodeBc1( byte[] src, int w, int h, byte[] dst )
	{
		var pos = 0;
		var rgb = new byte[16 * 3];
		var a = new byte[16];
		for ( var y = 0; y < h; y += 4 )
		for ( var x = 0; x < w; x += 4 )
		{
			ColorBlock( src, pos, rgb, a, true );
			pos += 8;
			Store( dst, w, h, x, y, rgb, a, null, false );
		}
	}

	public static void DecodeBc2( byte[] src, int w, int h, byte[] dst, bool premultiplied )
	{
		var pos = 0;
		var rgb = new byte[16 * 3];
		var a = new byte[16];
		var alpha = new byte[16];
		for ( var y = 0; y < h; y += 4 )
		for ( var x = 0; x < w; x += 4 )
		{
			for ( var i = 0; i < 16; i++ )
			{
				var b = src[pos + (i >> 1)];
				alpha[i] = (byte)(((i & 1) == 0 ? b & 0xF : b >> 4) * 0x11);
			}
			ColorBlock( src, pos + 8, rgb, a, false );
			pos += 16;
			Store( dst, w, h, x, y, rgb, a, alpha, premultiplied );
		}
	}

	public static void DecodeBc3( byte[] src, int w, int h, byte[] dst, bool premultiplied )
	{
		var pos = 0;
		var rgb = new byte[16 * 3];
		var a = new byte[16];
		var alpha = new byte[16];
		var table = new int[8];
		for ( var y = 0; y < h; y += 4 )
		for ( var x = 0; x < w; x += 4 )
		{
			int a0 = src[pos], a1 = src[pos + 1];
			table[0] = a0; table[1] = a1;
			if ( a0 > a1 )
				for ( var k = 1; k <= 6; k++ ) table[1 + k] = (a0 * (7 - k) + a1 * k + 3) / 7;
			else
			{
				for ( var k = 1; k <= 4; k++ ) table[1 + k] = (a0 * (5 - k) + a1 * k + 2) / 5;
				table[6] = 0; table[7] = 255;
			}
			ulong bits = 0;
			for ( var i = 0; i < 6; i++ ) bits |= (ulong)src[pos + 2 + i] << (8 * i);
			for ( var i = 0; i < 16; i++ ) alpha[i] = (byte)table[(int)((bits >> (3 * i)) & 7)];

			ColorBlock( src, pos + 8, rgb, a, false );
			pos += 16;
			Store( dst, w, h, x, y, rgb, a, alpha, premultiplied );
		}
	}

	// Bloque de color de 8 B: dos colores 565 y 16 índices de 2 bit. rgb = 16×(R,G,B). a = alfa de BC1 (255 o 0).
	static void ColorBlock( byte[] src, int pos, byte[] rgb, byte[] a, bool bc1 )
	{
		int c0 = src[pos] | (src[pos + 1] << 8);
		int c1 = src[pos + 2] | (src[pos + 3] << 8);
		uint bits = BitConverter.ToUInt32( src, pos + 4 );
		Span<int> r = stackalloc int[4], g = stackalloc int[4], b = stackalloc int[4];
		r[0] = ((c0 >> 11) & 0x1F) * 255 / 31; g[0] = ((c0 >> 5) & 0x3F) * 255 / 63; b[0] = (c0 & 0x1F) * 255 / 31;
		r[1] = ((c1 >> 11) & 0x1F) * 255 / 31; g[1] = ((c1 >> 5) & 0x3F) * 255 / 63; b[1] = (c1 & 0x1F) * 255 / 31;
		var four = c0 > c1;
		if ( four )
		{
			r[2] = (2 * r[0] + r[1]) / 3; g[2] = (2 * g[0] + g[1]) / 3; b[2] = (2 * b[0] + b[1]) / 3;
			r[3] = (2 * r[1] + r[0]) / 3; g[3] = (2 * g[1] + g[0]) / 3; b[3] = (2 * b[1] + b[0]) / 3;
		}
		else
		{
			r[2] = (r[0] + r[1]) / 2; g[2] = (g[0] + g[1]) / 2; b[2] = (b[0] + b[1]) / 2;
			r[3] = 0; g[3] = 0; b[3] = 0;
		}
		for ( var i = 0; i < 16; i++ )
		{
			var idx = (int)((bits >> (2 * i)) & 3);
			rgb[i * 3] = (byte)r[idx]; rgb[i * 3 + 1] = (byte)g[idx]; rgb[i * 3 + 2] = (byte)b[idx];
			a[i] = (byte)(bc1 && !four && idx == 3 ? 0 : 255);
		}
	}

	static void Store( byte[] dst, int w, int h, int x, int y, byte[] rgb, byte[] colorAlpha, byte[] alpha, bool premultiplied )
	{
		for ( var j = 0; j < 4 && y + j < h; j++ )
		for ( var i = 0; i < 4 && x + i < w; i++ )
		{
			var k = j * 4 + i;
			int r = rgb[k * 3], g = rgb[k * 3 + 1], b = rgb[k * 3 + 2];
			var a = alpha != null ? alpha[k] : colorAlpha[k];
			if ( premultiplied && a > 0 )
			{
				r = Math.Min( (int)Math.Round( r * 255.0 / a ), 255 );
				g = Math.Min( (int)Math.Round( g * 255.0 / a ), 255 );
				b = Math.Min( (int)Math.Round( b * 255.0 / a ), 255 );
			}
			var o = ((y + j) * w + x + i) * 4;
			dst[o] = (byte)b; dst[o + 1] = (byte)g; dst[o + 2] = (byte)r; dst[o + 3] = a;
		}
	}
}
