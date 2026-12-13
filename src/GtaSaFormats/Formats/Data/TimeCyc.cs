using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GtaSa.Formats.Data;

/// <summary>Climas del juego (<c>eWeatherType</c>): el índice de columna de <c>timecyc.dat</c>.</summary>
public enum WeatherType : short
{
	Undefined = -1,
	ExtraSunnyLA = 0, SunnyLA, ExtraSunnySmogLA, SunnySmogLA, CloudyLA,
	SunnySF, ExtraSunnySF, CloudySF, RainySF, FoggySF,
	SunnyVegas, ExtraSunnyVegas, CloudyVegas,
	ExtraSunnyCountryside, SunnyCountryside, CloudyCountryside, RainyCountryside,
	ExtraSunnyDesert, SunnyDesert, SandstormDesert,
	/// <summary>Colores bajo el agua (<c>CWeather::UnderWaterness</c>).</summary>
	Underwater,
	/// <summary>Colores extra de interiores y cajas <c>tcyc</c> (horas 0–7 = colores 0–7).</summary>
	ExtraColours1,
	/// <summary>Colores extra 8–15.</summary>
	ExtraColours2,
}

/// <summary>
/// Una fila de <c>timecyc.dat</c> (un clima a una hora) con los valores <b>como los guarda el juego</b> en los arreglos de
/// <c>CTimeCycle</c> tras <c>CTimeCycle::Initialise</c> (0x5BBAC0), conversiones incluidas: tamaños × 10 + 0,5 en
/// <c>int8</c>, alfas de posfx × 2 en <c>uint8</c>, distancias en <c>int16</c>, el resto truncado a byte (el ejecutable
/// guarda el byte bajo del entero, verificado en el desensamblado).
/// </summary>
public struct TimeCycEntry
{
	/// <summary>Ambiente de los edificios (<c>Amb</c>, columnas 1–3).</summary>
	public byte AmbR, AmbG, AmbB;
	/// <summary>Ambiente de peds, coches y objetos sin prelight (<c>Amb_Obj</c>).</summary>
	public byte AmbObjR, AmbObjG, AmbObjB;
	/// <summary>Columna <c>Dir</c>: se lee y el juego no la usa.</summary>
	public byte DirR, DirG, DirB;
	public byte SkyTopR, SkyTopG, SkyTopB;
	/// <summary>Cielo en el horizonte; también es el color de la niebla (<c>CTimeCycle::GetFogRed</c>).</summary>
	public byte SkyBotR, SkyBotG, SkyBotB;
	public byte SunCoreR, SunCoreG, SunCoreB;
	public byte SunCoronaR, SunCoronaG, SunCoronaB;
	/// <summary><c>int8( valor · 10 + 0,5 )</c>.</summary>
	public sbyte SunSize, SpriteSize, SpriteBrightness;
	public byte ShadowStrength, LightShadowStrength, PoleShadowStrength;
	/// <summary>Distancia lejana y comienzo de la niebla, metros (<c>int16</c>).</summary>
	public short FarClip, FogStart;
	/// <summary><c>uint8( valor · 10 + 0,5 )</c>.</summary>
	public byte LightsOnGroundBrightness;
	public byte LowCloudsR, LowCloudsG, LowCloudsB;
	public byte FluffyCloudsBottomR, FluffyCloudsBottomG, FluffyCloudsBottomB;
	public byte WaterR, WaterG, WaterB, WaterA;
	/// <summary>Corrección de color 1 y 2 (<c>CPostEffects</c>); el alfa es <c>uint8( alfa · 2 )</c>.</summary>
	public byte PostFx1R, PostFx1G, PostFx1B, PostFx1A;
	public byte PostFx2R, PostFx2G, PostFx2B, PostFx2A;
	public byte CloudAlpha, HighLightMinIntensity, WaterFogAlpha;
	/// <summary>
	/// <c>uint8( (uint8)dirMult · 100 )</c> (<c>m_nDirectionalMult</c>). Solo vale si <see cref="HasDirectionalMult"/>: el
	/// <c>timecyc.dat</c> de PC no trae la columna 52 y el ejecutable usa lo que haya en la pila (ver <see cref="TimeCycFile"/>).
	/// </summary>
	public byte DirectionalMult;
	/// <summary>
	/// Hay valor para la columna 52, de esta línea o heredado de una anterior (<c>timecycp.dat</c> la trae; el
	/// <c>timecyc.dat</c> de PC nunca).
	/// </summary>
	public bool HasDirectionalMult;
	/// <summary>Campos que asignó el <c>sscanf</c> del juego en esta línea (51 o 52 en una línea sana).</summary>
	public int FieldsRead;
	/// <summary>Número de línea (desde 1) en el archivo.</summary>
	public int Line;
}

/// <summary>
/// <c>data/timecyc.dat</c>: 23 climas × 8 horas (<see cref="TimeCycFile.HourSamples"/>), una línea de 51 valores por fila
/// (<c>CTimeCycle::Initialise</c>, 0x5BBAC0). Como el juego: se saltan las líneas vacías o que empiezan por <c>/</c>
/// (tras quitar espacios iniciales, <c>CFileLoader::LoadLine</c> cambia los caracteres de control y las comas por
/// espacios) y cada línea se lee con el mismo <c>sscanf</c>. Las variables del <c>sscanf</c> son las mismas para todas
/// las líneas: un campo que la línea no trae <b>conserva el valor de la línea anterior</b>. Eso importa en la línea 320
/// de la instalación (SANDSTORM_DESERT 22:00), que trae <c>255</c> en vez de los tres valores del ambiente: todo se
/// corre y el <c>%d</c> del campo 20 se encuentra con un <c>2.00</c>, lee el 2 y el siguiente <c>%d</c> falla en el
/// punto, así que solo se asignan 20 campos.
/// <para>
/// El <c>timecyc.dat</c> de PC no trae la columna 52 (<c>DirectionalMult</c>): el juego la deja sin inicializar en la pila.
/// <c>timecycp.dat</c> (de PS2: alfas de posfx en 0–127) la trae, pero el ejecutable de PC no abre ese archivo.
/// </para>
/// </summary>
public sealed class TimeCycFile
{
	public const int Weathers = 23;
	public const int Hours = 8;
	/// <summary>Columnas que lee el <c>sscanf</c> de <c>CTimeCycle::Initialise</c>.</summary>
	public const int Columns = 52;

	/// <summary>Hora de cada fila (<c>eTimeType</c>) más el 24 de cierre (<c>TimeSamples</c>, 0x8CDECC).</summary>
	public static readonly int[] HourSamples = { 0, 5, 6, 7, 12, 19, 20, 22, 24 };

	/// <summary>Formato del <c>sscanf</c> del juego, una letra por campo (<c>d</c> = <c>%d</c>, <c>f</c> = <c>%f</c>).</summary>
	public const string ScanFormat =
		"ddd" + "ddd" + "ddd" + "ddd" + "ddd" + "ddd" + "ddd" + // Amb, Amb_Obj, Dir, SkyTop, SkyBot, SunCore, SunCorona
		"fff" + "ddd" + "fff" + // SunSz SprSz SprBght, Shdw LightShd PoleShd, FarClp FogSt LightOnGround
		"ddd" + "ddd" + // LowClouds, BottomClouds
		"ffff" + "ffff" + "ffff" + // Water RGBA, Alpha1 RGB1, Alpha2 RGB2
		"f" + "d" + "d" + "f"; // CloudAlpha, HighLightMinIntensity, WaterFogAlpha, DirMult

	/// <summary>Filas por [hora, clima], como <c>CTimeCycle</c> (<c>Colors&lt;T&gt;[NUM_HOURS][NUM_WEATHERS]</c>).</summary>
	public readonly TimeCycEntry[,] Entries = new TimeCycEntry[Hours, Weathers];

	/// <summary>
	/// Los 52 destinos del <c>sscanf</c> tras leer cada fila, por [hora, clima] (para validar contra el <c>sscanf</c> de la
	/// CRT: <c>_scripts/timecyc_validate.py</c>). Un campo nunca asignado vale 0.
	/// </summary>
	public readonly double[,][] Scanned = new double[Hours, Weathers][];

	/// <summary>Avisos del lector (líneas con menos campos, como el <c>NOTSA_LOG_WARN</c> de gta-reversed).</summary>
	public readonly List<string> Warnings = new List<string>();

	public ref TimeCycEntry this[int hour, WeatherType weather] => ref Entries[hour, (int)weather];

	public static TimeCycFile Parse( byte[] data )
	{
		if ( data == null ) throw new ArgumentNullException( nameof( data ) );
		var lines = Encoding.Latin1.GetString( data ).Split( '\n' );
		var file = new TimeCycFile();
		int next = 0;

		// Los destinos del sscanf: ints y floats separados, persistentes entre líneas (pila de Initialise).
		var vals = new double[Columns];
		var assigned = new bool[Columns];

		for ( int w = 0; w < Weathers; w++ )
		{
			for ( int h = 0; h < Hours; h++ )
			{
				string line = null;
				int lineNumber = 0;
				while ( next < lines.Length )
				{
					var l = Sanitize( lines[next++] );
					if ( l.Length > 0 && l[0] != '/' ) { line = l; lineNumber = next; break; }
				}
				if ( line == null )
					throw new InvalidDataException( $"timecyc: fin del archivo en el clima {w}, hora {h} (faltan filas)" );

				int n = Scan( line, ScanFormat, vals, assigned );
				if ( w == 0 && h == 0 && n < Columns - 1 )
					throw new InvalidDataException( $"timecyc: la primera fila (línea {lineNumber}) tiene {n} campos" );
				if ( n < Columns - 1 )
					file.Warnings.Add( $"línea {lineNumber} ({(WeatherType)w} {HourSamples[h]} h): {Math.Max( n, 0 )} campos de 51; el resto conserva los de la línea anterior" );

				file.Entries[h, w] = Convert( vals, n, lineNumber, assigned[Columns - 1] );
				var copy = new double[Columns];
				Array.Copy( vals, copy, Columns );
				file.Scanned[h, w] = copy;
			}
		}
		return file;
	}

	/// <summary><c>CFileLoader::LoadLine</c>: caracteres de control y comas → espacio; sin espacios al principio.</summary>
	static string Sanitize( string raw )
	{
		var sb = new StringBuilder( raw.Length );
		foreach ( var c in raw ) sb.Append( c < ' ' || c == ',' ? ' ' : c );
		return sb.ToString().TrimStart( ' ' );
	}

	/// <summary>
	/// Asignación de <c>CTimeCycle::Initialise</c>: mismos tipos y truncados que el ejecutable (<c>__ftol2</c> trunca hacia
	/// cero y se guarda el byte o la palabra baja).
	/// </summary>
	static TimeCycEntry Convert( double[] v, int n, int line, bool hasDirMult )
	{
		byte B( int i ) => unchecked( (byte)(int)v[i] );
		byte Bf( float x ) => unchecked( (byte)Ftol( x ) );
		float F( int i ) => (float)v[i];
		var e = new TimeCycEntry
		{
			AmbR = B( 0 ), AmbG = B( 1 ), AmbB = B( 2 ),
			AmbObjR = B( 3 ), AmbObjG = B( 4 ), AmbObjB = B( 5 ),
			DirR = B( 6 ), DirG = B( 7 ), DirB = B( 8 ),
			SkyTopR = B( 9 ), SkyTopG = B( 10 ), SkyTopB = B( 11 ),
			SkyBotR = B( 12 ), SkyBotG = B( 13 ), SkyBotB = B( 14 ),
			SunCoreR = B( 15 ), SunCoreG = B( 16 ), SunCoreB = B( 17 ),
			SunCoronaR = B( 18 ), SunCoronaG = B( 19 ), SunCoronaB = B( 20 ),
			SunSize = unchecked( (sbyte)Ftol( F( 21 ) * 10f + 0.5f ) ),
			SpriteSize = unchecked( (sbyte)Ftol( F( 22 ) * 10f + 0.5f ) ),
			SpriteBrightness = unchecked( (sbyte)Ftol( F( 23 ) * 10f + 0.5f ) ),
			ShadowStrength = B( 24 ), LightShadowStrength = B( 25 ), PoleShadowStrength = B( 26 ),
			FarClip = unchecked( (short)Ftol( F( 27 ) ) ),
			FogStart = unchecked( (short)Ftol( F( 28 ) ) ),
			LightsOnGroundBrightness = Bf( F( 29 ) * 10f + 0.5f ),
			LowCloudsR = B( 30 ), LowCloudsG = B( 31 ), LowCloudsB = B( 32 ),
			FluffyCloudsBottomR = B( 33 ), FluffyCloudsBottomG = B( 34 ), FluffyCloudsBottomB = B( 35 ),
			WaterR = Bf( F( 36 ) ), WaterG = Bf( F( 37 ) ), WaterB = Bf( F( 38 ) ), WaterA = Bf( F( 39 ) ),
			PostFx1A = Bf( F( 40 ) * 2f ), PostFx1R = Bf( F( 41 ) ), PostFx1G = Bf( F( 42 ) ), PostFx1B = Bf( F( 43 ) ),
			PostFx2A = Bf( F( 44 ) * 2f ), PostFx2R = Bf( F( 45 ) ), PostFx2G = Bf( F( 46 ) ), PostFx2B = Bf( F( 47 ) ),
			CloudAlpha = Bf( F( 48 ) ), HighLightMinIntensity = B( 49 ), WaterFogAlpha = B( 50 ),
			// m_nDirectionalMult = uint8( (uint8)dirMult · 100 ): primero se trunca a byte y luego se multiplica (0x5BBFC9).
			DirectionalMult = hasDirMult ? unchecked( (byte)Ftol( (byte)Ftol( F( 51 ) ) * 100f ) ) : (byte)0,
			HasDirectionalMult = hasDirMult,
			FieldsRead = Math.Max( n, 0 ),
			Line = line,
		};
		return e;
	}

	/// <summary><c>__ftol2</c>: trunca hacia cero (fuera de rango da 0x80000000, como x87).</summary>
	static int Ftol( float x )
	{
		if ( float.IsNaN( x ) || x >= 2147483648f || x < -2147483648f ) return int.MinValue;
		return (int)x;
	}

	/// <summary>
	/// <c>sscanf</c> de la CRT con <c>%d</c> y <c>%f</c> separados por espacios. Devuelve los campos asignados (−1 si la
	/// entrada se acaba antes del primero). Un campo que no se asigna conserva su valor anterior en <paramref name="vals"/>.
	/// </summary>
	public static int Scan( string s, string format, double[] vals, bool[] assigned = null )
	{
		int pos = 0, count = 0;
		for ( int f = 0; f < format.Length; f++ )
		{
			while ( pos < s.Length && IsSpace( s[pos] ) ) pos++;
			if ( pos >= s.Length ) return count == 0 ? -1 : count;
			int start = pos;
			if ( format[f] == 'd' )
			{
				if ( s[pos] == '+' || s[pos] == '-' ) pos++;
				int digits = pos;
				while ( pos < s.Length && s[pos] >= '0' && s[pos] <= '9' ) pos++;
				if ( pos == digits ) return count;
				// %d de la CRT de Microsoft: desborda sin error (se queda con los 32 bits bajos).
				long acc = 0;
				for ( int i = digits; i < pos; i++ ) acc = unchecked( acc * 10 + (s[i] - '0') );
				if ( s[start] == '-' ) acc = -acc;
				vals[f] = unchecked( (int)acc );
			}
			else
			{
				if ( s[pos] == '+' || s[pos] == '-' ) pos++;
				int mant = 0;
				while ( pos < s.Length && s[pos] >= '0' && s[pos] <= '9' ) { pos++; mant++; }
				if ( pos < s.Length && s[pos] == '.' )
				{
					pos++;
					while ( pos < s.Length && s[pos] >= '0' && s[pos] <= '9' ) { pos++; mant++; }
				}
				if ( mant == 0 ) return count;
				if ( pos < s.Length && (s[pos] == 'e' || s[pos] == 'E') )
				{
					int save = pos++;
					if ( pos < s.Length && (s[pos] == '+' || s[pos] == '-') ) pos++;
					int exp = pos;
					while ( pos < s.Length && s[pos] >= '0' && s[pos] <= '9' ) pos++;
					if ( pos == exp ) pos = save;
				}
				vals[f] = float.Parse( s.AsSpan( start, pos - start ), NumberStyles.Float, CultureInfo.InvariantCulture );
			}
			if ( assigned != null ) assigned[f] = true;
			count++;
		}
		return count;
	}

	static bool IsSpace( char c ) => c == ' ' || c == '\t' || c == '\n' || c == '\v' || c == '\f' || c == '\r';
}
