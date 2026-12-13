using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GtaSa.Formats.Dff;

namespace GtaSa.Formats.Data;

/// <summary>Efecto del daño por choque (<c>eObjectColDamageEffect</c>, columna I de <c>object.dat</c>).</summary>
public enum ObjectDamageEffect : byte
{
	None = 0,
	ChangeModel = 1,
	SmashCompletely = 20,
	ChangeThenSmash = 21,
	Breakable = 200,
	/// <summary>Rompible que no se repone (el juego lo dice en el comentario; el código lo trata igual que 200).</summary>
	BreakableRemoved = 202,
}

/// <summary>Respuesta especial al choque (<c>eObjectSpecialColResponseCases</c>, columna J).</summary>
public enum ObjectSpecialResponse : byte
{
	None = 0, Lamppost = 1, SmallBox = 2, BigBox = 3, FencePart = 4, Grenade = 5, SwingDoor = 6, LockDoor = 7, Hanging = 8, PoolBall = 9,
}

/// <summary>Cuándo se dispara el efecto de partículas (<c>eObjectFxType</c>).</summary>
public enum ObjectFxType : byte { None = 0, PlayOnHit = 1, PlayOnDestroyed = 2, PlayOnHitDestroyed = 3 }

/// <summary>Cómo lo rompe una bala (<c>eObjectBreakMode</c>).</summary>
public enum ObjectGunBreakMode : uint { NotByGun = 0, ByGun = 1, Smashable = 2 }

/// <summary>
/// Una entrada de <c>CObjectData::ms_aObjectInfo</c> (0x50 B en el juego): la física y el daño de los objetos dinámicos.
/// Unidades del juego: masa en "kg", velocidades en m por paso de 1/50 s.
/// </summary>
public sealed class ObjectInfo : IEquatable<ObjectInfo>
{
	public float Mass, TurnMass, AirResistance, Elasticity, BuoyancyConstant, UprootLimit, ColDamageMultiplier;
	public ObjectDamageEffect DamageEffect;
	public ObjectSpecialResponse SpecialResponse;
	/// <summary><c>m_nCameraAvoidObject</c>: 0 no, 1 sí, 2 (solo el por defecto) desconocido.</summary>
	public byte CameraAvoid;
	public bool CausesExplosion;
	public ObjectFxType FxType;
	public RwV3 FxOffset;
	/// <summary>Nombre del sistema de partículas (<c>FindFxSystemBP</c>) si <see cref="FxType"/> &gt; 0; null si no.</summary>
	public string FxName;
	public float SmashMultiplier;
	public RwV3 BreakVelocity;
	public float BreakVelocityRand;
	public ObjectGunBreakMode GunBreakMode;
	public uint SparksOnImpact;

	/// <summary><c>CObjectData::SetObjectData</c>: masa ≥ 99998 = sin gravedad, choques sin fuerza (inamovible).</summary>
	public bool Immovable => Mass >= 99998f;

	/// <summary>Copia campo a campo (s&amp;box no permite <c>MemberwiseClone</c>).</summary>
	public ObjectInfo Clone() => new ObjectInfo
	{
		Mass = Mass, TurnMass = TurnMass, AirResistance = AirResistance, Elasticity = Elasticity, BuoyancyConstant = BuoyancyConstant,
		UprootLimit = UprootLimit, ColDamageMultiplier = ColDamageMultiplier, DamageEffect = DamageEffect, SpecialResponse = SpecialResponse,
		CameraAvoid = CameraAvoid, CausesExplosion = CausesExplosion, FxType = FxType, FxOffset = FxOffset, FxName = FxName,
		SmashMultiplier = SmashMultiplier, BreakVelocity = BreakVelocity, BreakVelocityRand = BreakVelocityRand,
		GunBreakMode = GunBreakMode, SparksOnImpact = SparksOnImpact,
	};

	/// <summary><c>CObjectData::operator==</c>: todos los campos (el sistema de partículas por puntero → por nombre).</summary>
	public bool Equals( ObjectInfo o ) => o != null
		&& Mass == o.Mass && TurnMass == o.TurnMass && AirResistance == o.AirResistance && Elasticity == o.Elasticity
		&& BuoyancyConstant.Equals( o.BuoyancyConstant ) && UprootLimit == o.UprootLimit && ColDamageMultiplier == o.ColDamageMultiplier
		&& DamageEffect == o.DamageEffect && SpecialResponse == o.SpecialResponse && CameraAvoid == o.CameraAvoid
		&& CausesExplosion == o.CausesExplosion && FxType == o.FxType
		&& FxOffset.X == o.FxOffset.X && FxOffset.Y == o.FxOffset.Y && FxOffset.Z == o.FxOffset.Z
		&& string.Equals( FxName, o.FxName, StringComparison.OrdinalIgnoreCase )
		&& SmashMultiplier == o.SmashMultiplier
		&& BreakVelocity.X == o.BreakVelocity.X && BreakVelocity.Y == o.BreakVelocity.Y && BreakVelocity.Z == o.BreakVelocity.Z
		&& BreakVelocityRand == o.BreakVelocityRand && GunBreakMode == o.GunBreakMode && SparksOnImpact == o.SparksOnImpact;

	public override bool Equals( object obj ) => Equals( obj as ObjectInfo );
	public override int GetHashCode() => HashCode.Combine( Mass, UprootLimit, DamageEffect, SpecialResponse );
}

/// <summary>Una línea de datos de <c>object.dat</c> tal como la leyó el <c>sscanf</c> (para validar y volcar).</summary>
public sealed class ObjectDatLine
{
	public int Line;
	public string Model;
	/// <summary>Campos asignados por el <c>sscanf</c> (el juego pide ≥ 13; 24 con los datos de rotura).</summary>
	public int FieldsRead;
	public float PercentSubmerged;
	/// <summary>Los valores leídos (antes del deduplicado).</summary>
	public ObjectInfo Info;
	/// <summary>¿Existe el modelo? Si no, el juego descarta la línea sin gastar una entrada.</summary>
	public bool ModelFound;
	/// <summary>Índice que quedó en el modelo (<c>m_nObjectInfoIndex</c>), o -1 si el modelo no existe.</summary>
	public int Index = -1;
}

/// <summary>
/// <c>data/object.dat</c> como <c>CObjectData::Initialise</c> (0x5B5360): las entradas 0–4 por defecto, una línea por modelo
/// leída con <c>CFileLoader::LoadLine</c> (comas y caracteres de control → espacio) y el mismo <c>sscanf</c>
/// (<c>"%s %f %f %f %f %f %f %f %d %d %d %d %d %f %f %f %s %f %f %f %f %f %d %d"</c>). Las líneas que empiezan por <c>;</c> se
/// saltan y la primera que empieza por <c>*</c> termina el archivo. Cada línea con modelo existente busca una entrada igual
/// (atajos a 0–3 para las inamovibles sin daño) o abre una nueva: <see cref="ModelIndex"/> es <c>m_nObjectInfoIndex</c>.
/// Una instancia del IPL cuyo modelo tiene índice es un <c>CDummyObject</c> → <c>CObject</c>; sin índice, un <c>CBuilding</c>.
/// </summary>
public sealed class ObjectDatFile
{
	/// <summary><c>CObjectData::NUM_OBJECT_INFOS</c>.</summary>
	public const int MaxInfos = 160;
	const int FirstFree = 5;

	/// <summary><c>ms_aObjectInfo</c> usadas (0..<see cref="Count"/>-1).</summary>
	public readonly List<ObjectInfo> Infos = new List<ObjectInfo>();
	/// <summary>Modelo (sin mayúsculas) → índice de <see cref="Infos"/>. Los que no están son edificios.</summary>
	public readonly Dictionary<string, int> ModelIndex = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
	public readonly List<ObjectDatLine> Lines = new List<ObjectDatLine>();
	/// <summary>Línea con <c>*</c> que cortó la lectura (0 si se llegó al final).</summary>
	public int StoppedAtLine;

	public int Count => Infos.Count;
	public ObjectInfo Default => Infos[0];

	/// <summary>Datos del modelo, o null si es un edificio (<c>m_nObjectInfoIndex == -1</c>).</summary>
	public ObjectInfo Get( string model ) => model != null && ModelIndex.TryGetValue( model, out var i ) ? Infos[i] : null;

	/// <summary>
	/// Lee el archivo. <paramref name="modelExists"/> = <c>CModelInfo::GetModelInfo( nombre )</c> (cualquier modelo de los IDE ya
	/// cargados; sin mayúsculas). Null = todos existen.
	/// </summary>
	public static ObjectDatFile Parse( byte[] data, Func<string, bool> modelExists = null )
	{
		if ( data == null ) throw new ArgumentNullException( nameof( data ) );
		var f = new ObjectDatFile();
		var d0 = new ObjectInfo
		{
			Mass = 99999f, TurnMass = 99999f, AirResistance = 0.99f, Elasticity = 0.1f, BuoyancyConstant = 1599.9841f,
			UprootLimit = 0f, ColDamageMultiplier = 1f, CameraAvoid = 2,
		};
		var d1 = d0.Clone(); d1.CameraAvoid = 0;
		var d2 = d0.Clone(); d2.SpecialResponse = ObjectSpecialResponse.FencePart;
		var d3 = d0.Clone(); d3.CameraAvoid = 0; d3.SpecialResponse = ObjectSpecialResponse.FencePart;
		var d4 = d0.Clone(); d4.SpecialResponse = ObjectSpecialResponse.Grenade;
		f.Infos.AddRange( new[] { d0, d1, d2, d3, d4 } );

		var text = Encoding.Latin1.GetString( data );
		var number = 0;
		var start = 0;
		var vals = new object[24];
		while ( start < text.Length )
		{
			var end = text.IndexOf( '\n', start );
			if ( end < 0 ) end = text.Length;
			number++;
			// CFileMgr::ReadLine se queda con lo anterior al '\n'; LoadLine cambia comas y control por espacio y salta el blanco inicial.
			var chars = text.Substring( start, end - start ).ToCharArray();
			start = end + 1;
			for ( var i = 0; i < chars.Length; i++ ) if ( chars[i] < ' ' || chars[i] == ',' ) chars[i] = ' ';
			var line = new string( chars ).TrimStart( ' ' );
			if ( line.Length == 0 || line[0] == ';' ) continue;
			if ( line[0] == '*' ) { f.StoppedAtLine = number; break; }

			// memset( &curInfo, 0, sizeof ) y luego el sscanf.
			Array.Clear( vals );
			var n = Scan( line, Format, vals );
			var info = new ObjectInfo
			{
				Mass = F( vals[1] ), TurnMass = F( vals[2] ), AirResistance = F( vals[3] ), Elasticity = F( vals[4] ),
				UprootLimit = F( vals[6] ), ColDamageMultiplier = F( vals[7] ),
				// Se leen como int de 32 bits y se guardan en uint8.
				DamageEffect = (ObjectDamageEffect)unchecked( (byte)I( vals[8] ) ),
				SpecialResponse = (ObjectSpecialResponse)unchecked( (byte)I( vals[9] ) ),
				CameraAvoid = unchecked( (byte)I( vals[10] ) ),
				CausesExplosion = unchecked( (byte)I( vals[11] ) ) != 0,
				FxType = (ObjectFxType)unchecked( (byte)I( vals[12] ) ),
				FxOffset = new RwV3( F( vals[13] ), F( vals[14] ), F( vals[15] ) ),
				SmashMultiplier = F( vals[17] ),
				BreakVelocity = new RwV3( F( vals[18] ), F( vals[19] ), F( vals[20] ) ),
				BreakVelocityRand = F( vals[21] ),
				GunBreakMode = (ObjectGunBreakMode)unchecked( (uint)I( vals[22] ) ),
				SparksOnImpact = unchecked( (uint)I( vals[23] ) ),
			};
			// m_pFxSystemBP = iFxType > 0 ? g_fxMan.FindFxSystemBP( effectName ) : nullptr.
			if ( I( vals[12] ) > 0 ) info.FxName = vals[16] as string;
			var percent = F( vals[5] );
			// fBuoyancy = (100 / fPercentSubmerged) · (m_fMass / 125), en float como el juego.
			info.BuoyancyConstant = (100f / percent) * (info.Mass / 125f);

			var model = vals[0] as string ?? "";
			var entry = new ObjectDatLine { Line = number, Model = model, FieldsRead = Math.Max( n, 0 ), PercentSubmerged = percent, Info = info };
			f.Lines.Add( entry );
			entry.ModelFound = model.Length > 0 && (modelExists == null || modelExists( model ));
			if ( !entry.ModelFound ) continue; // el modelo no existe: la entrada no se gasta

			// Atajos de las inamovibles sin daño: 0/1 (según la cámara) y 2/3 (vallas).
			if ( info.Mass == d0.Mass && info.ColDamageMultiplier == d0.ColDamageMultiplier && info.DamageEffect == d0.DamageEffect )
			{
				if ( info.SpecialResponse == d0.SpecialResponse ) { entry.Index = info.CameraAvoid == 0 ? 0 : 1; f.ModelIndex[model] = entry.Index; continue; }
				if ( info.SpecialResponse == d2.SpecialResponse ) { entry.Index = info.CameraAvoid == 0 ? 2 : 3; f.ModelIndex[model] = entry.Index; continue; }
			}
			var found = f.Infos.FindIndex( x => x.Equals( info ) );
			if ( found < 0 )
			{
				if ( f.Infos.Count >= MaxInfos )
					throw new InvalidDataException( $"object.dat línea {number}: más de {MaxInfos} entradas distintas (el juego se saldría de ms_aObjectInfo)." );
				found = f.Infos.Count;
				f.Infos.Add( info );
			}
			entry.Index = found;
			f.ModelIndex[model] = found;
		}
		return f;
	}

	const string Format = "sfffffffdddddfffsfffffdd";

	static float F( object v ) => v is float x ? x : 0f;
	static int I( object v ) => v is int x ? x : 0;

	/// <summary>
	/// <c>sscanf</c> de la CRT con <c>%s</c>, <c>%d</c> y <c>%f</c> separados por espacios: devuelve los campos asignados (−1 si la
	/// entrada se acaba antes del primero) y deja los no asignados como estaban.
	/// </summary>
	static int Scan( string s, string format, object[] vals )
	{
		int pos = 0, count = 0;
		for ( var f = 0; f < format.Length; f++ )
		{
			while ( pos < s.Length && IsSpace( s[pos] ) ) pos++;
			if ( pos >= s.Length ) return count == 0 ? -1 : count;
			var start = pos;
			switch ( format[f] )
			{
				case 's':
					while ( pos < s.Length && !IsSpace( s[pos] ) ) pos++;
					vals[f] = s.Substring( start, pos - start );
					break;
				case 'd':
				{
					if ( s[pos] == '+' || s[pos] == '-' ) pos++;
					var digits = pos;
					while ( pos < s.Length && s[pos] >= '0' && s[pos] <= '9' ) pos++;
					if ( pos == digits ) return count;
					long acc = 0;
					for ( var i = digits; i < pos; i++ ) acc = unchecked( acc * 10 + (s[i] - '0') );
					if ( s[start] == '-' ) acc = -acc;
					vals[f] = unchecked( (int)acc );
					break;
				}
				default:
				{
					if ( s[pos] == '+' || s[pos] == '-' ) pos++;
					var mant = 0;
					while ( pos < s.Length && s[pos] >= '0' && s[pos] <= '9' ) { pos++; mant++; }
					if ( pos < s.Length && s[pos] == '.' )
					{
						pos++;
						while ( pos < s.Length && s[pos] >= '0' && s[pos] <= '9' ) { pos++; mant++; }
					}
					if ( mant == 0 ) return count;
					if ( pos < s.Length && (s[pos] == 'e' || s[pos] == 'E') )
					{
						var save = pos++;
						if ( pos < s.Length && (s[pos] == '+' || s[pos] == '-') ) pos++;
						var exp = pos;
						while ( pos < s.Length && s[pos] >= '0' && s[pos] <= '9' ) pos++;
						if ( pos == exp ) pos = save;
					}
					vals[f] = float.Parse( s.AsSpan( start, pos - start ), NumberStyles.Float, CultureInfo.InvariantCulture );
					break;
				}
			}
			count++;
		}
		return count;
	}

	static bool IsSpace( char c ) => c == ' ' || c == '\t' || c == '\n' || c == '\v' || c == '\f' || c == '\r';
}
