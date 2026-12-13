using System;
using System.Collections.Generic;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Formats.World;

/// <summary>
/// Entrada/salida de un interior (<c>CEntryExit</c>, tarea 02j), en ejes y metros del juego. Port del constructor
/// (<c>CEntryExit::CEntryExit</c>, 0x43FA00) y de <c>IsInArea</c> (0x43E460).
/// </summary>
public sealed class EntryExit
{
	[Flags]
	public enum Flag
	{
		UnknownInterior = 1 << 0, UnknownPairing = 1 << 1, CreateLinkedPair = 1 << 2, RewardInterior = 1 << 3,
		UsedRewardEntrance = 1 << 4, CarsAndAircraft = 1 << 5, BikesAndMotorcycles = 1 << 6, DisableOnFoot = 1 << 7,
		AcceptNpcGroup = 1 << 8, FoodDateFlag = 1 << 9, UnknownBurglary = 1 << 10, DisableExit = 1 << 11,
		BurglaryAccess = 1 << 12, EnteredWithoutExit = 1 << 13, EnableAccess = 1 << 14, DeleteEnex = 1 << 15,
	}

	/// <summary>Posición en la lista del IPL (el índice del pool del juego).</summary>
	public int Index;
	public string Name;
	/// <summary>Rectángulo de la entrada (sin girar): izquierda, abajo, derecha, arriba.</summary>
	public float Left, Bottom, Right, Top;
	/// <summary><c>m_EntranceZ</c>: z de la entrada + 1.</summary>
	public float EntranceZ;
	/// <summary>Ángulo del rectángulo de entrada, radianes.</summary>
	public float EntranceAngleRad;
	/// <summary><c>m_ExitPos</c>: donde aparece quien llega aquí (z + 1).</summary>
	public RwV3 ExitPos;
	/// <summary>Rumbo de salida en grados (<c>m_ExitAngle</c>).</summary>
	public float ExitAngleDeg;
	public Flag Flags;
	/// <summary>Área (<c>m_Area</c>): 0 = mundo abierto; en un par enlazado, el área donde está la propia entrada.</summary>
	public int Area;
	public int SkyColor, NumPeds, TimeOn, TimeOff;
	/// <summary><c>m_Link</c>: la otra mitad de un par (<see cref="Flag.CreateLinkedPair"/>).</summary>
	public EntryExit Link;
	/// <summary><c>bEnableAccess</c>.</summary>
	public bool Enabled;

	public bool Has( Flag f ) => (Flags & f) != 0;

	/// <summary><c>GetPosition</c>: centro del rectángulo, z de entrada.</summary>
	public RwV3 Center => new RwV3( (Left + Right) * 0.5f, (Bottom + Top) * 0.5f, EntranceZ );

	/// <summary><c>GetLinkedOrThis</c>.</summary>
	public EntryExit LinkedOrThis => Link ?? this;

	/// <summary><c>IsVisibleByTime</c> → <c>CClock::GetIsTimeInRange</c>.</summary>
	public bool IsOpenAt( int hour ) => WorldRules.IsTimeInRange( TimeOn, TimeOff, hour );

	/// <summary>
	/// <c>CEntryExit::IsInArea</c>: ¿el punto está dentro del rectángulo de entrada (girado por el ángulo) y a menos de 1 m de la z?
	/// </summary>
	public bool IsInArea( RwV3 p )
	{
		float x = p.X, y = p.Y;
		if ( EntranceAngleRad != 0f )
		{
			// TransformEntrancePoint: SetRotateZ(ángulo) con la posición del centro, aplicado a (punto − centro).
			var c = Center;
			float dx = p.X - c.X, dy = p.Y - c.Y;
			var (s, co) = MathF.SinCos( EntranceAngleRad );
			x = co * dx - s * dy + c.X;
			y = s * dx + co * dy + c.Y;
		}
		return x >= Left && x <= Right && y >= Bottom && y <= Top && MathF.Abs( p.Z - EntranceZ ) < 1f;
	}

	/// <summary>Caja envolvente 2D del rectángulo girado (<c>AddEnExToWorld</c>), para buscar por zona.</summary>
	public void Bounds( out float minX, out float minY, out float maxX, out float maxY )
	{
		var c = Center;
		var (s, co) = MathF.SinCos( EntranceAngleRad );
		minX = minY = float.MaxValue; maxX = maxY = float.MinValue;
		foreach ( var (px, py) in new[] { (Right, Top), (Left, Bottom) } )
		{
			float dx = px - c.X, dy = py - c.Y;
			float x = c.X + co * dx - s * dy, y = c.Y + s * dx + co * dy;
			minX = MathF.Min( minX, x ); maxX = MathF.Max( maxX, x );
			minY = MathF.Min( minY, y ); maxY = MathF.Max( maxY, y );
		}
	}

	/// <summary>Distancia horizontal del punto al centro de la entrada.</summary>
	public float Distance2D( RwV3 p )
	{
		var c = Center;
		float dx = p.X - c.X, dy = p.Y - c.Y;
		return MathF.Sqrt( dx * dx + dy * dy );
	}
}

/// <summary>
/// Todas las entradas/salidas del juego (<c>CEntryExitManager</c>, 0x440D10 <c>Update</c>), en el orden de carga de los IPL, con
/// los pares enlazados como <c>LinkEntryExit</c>/<c>PostEntryExitsCreation</c>. Sin el guion de misiones: las entradas que el
/// script del juego mantiene cerradas (casas de robo, tiendas, etc.) se dejan abiertas (APROXIMACIÓN).
/// </summary>
public sealed class EntryExitTable
{
	public List<EntryExit> All { get; } = new();

	/// <summary>Cantidad de entradas que el juego dejaría cerradas hasta que el script las abra (con <c>BurglaryAccess</c>), abiertas aquí.</summary>
	public int OpenedBurglary { get; private set; }

	public EntryExitTable( MapData map )
	{
		foreach ( var li in map.Ipls )
		{
			foreach ( var e in li.Ipl.EntryExits )
			{
				var x = new EntryExit
				{
					Index = All.Count,
					Name = e.Name ?? "",
					Left = e.Enter.X - e.RangeX / 2f, Bottom = e.Enter.Y - e.RangeY / 2f,
					Right = e.Enter.X + e.RangeX / 2f, Top = e.Enter.Y + e.RangeY / 2f,
					EntranceZ = e.Enter.Z + 1f,
					EntranceAngleRad = e.EnterAngle * MathF.PI / 180f,
					ExitPos = new RwV3( e.Exit.X, e.Exit.Y, e.Exit.Z + 1f ),
					ExitAngleDeg = e.ExitAngle,
					Flags = (EntryExit.Flag)(ushort)e.Flags,
					Area = e.Area,
					SkyColor = e.SkyColor & 0xFF,
					NumPeds = e.NumPeds & 0xFF,
				};
				// El constructor: BurglaryAccess → abierta todo el día; si no, las horas del archivo. (UnknownBurglary elige 0–0 al azar
				// con 50 %: APROXIMACIÓN, no se sortea.)
				if ( x.Has( EntryExit.Flag.BurglaryAccess ) ) { x.TimeOn = 0; x.TimeOff = 24; }
				else { x.TimeOn = e.TimeOn & 0xFF; x.TimeOff = e.TimeOff & 0xFF; }
				x.Enabled = true;
				if ( x.Has( EntryExit.Flag.BurglaryAccess ) ) OpenedBurglary++;
				All.Add( x );
			}
		}

		// LinkEntryExit: la que tiene CreateLinkedPair se enlaza con la primera, del mismo nombre, que no lo tenga.
		foreach ( var e in All )
		{
			if ( !e.Has( EntryExit.Flag.CreateLinkedPair ) ) continue;
			foreach ( var o in All )
			{
				if ( o.Has( EntryExit.Flag.CreateLinkedPair ) || !string.Equals( o.Name, e.Name, StringComparison.OrdinalIgnoreCase ) ) continue;
				e.Link = o;
				// El juego solo enlaza la vuelta cuando se usa la entrada (TransitionStarted: m_Link->m_Link = this); aquí queda hecha.
				o.Link = e;
				o.TimeOn = 0; o.TimeOff = 24;
				break;
			}
		}
	}

	/// <summary>
	/// <c>CEntryExitManager::Update</c> (parte del jugador): las entradas habilitadas del punto que el jugador pisa. El juego prueba
	/// todas las del cuadrante; aquí se recorre la lista (son pocas, ~700).
	/// </summary>
	public IEnumerable<EntryExit> At( RwV3 player )
	{
		foreach ( var e in All )
			if ( e.Enabled && e.IsInArea( player ) ) yield return e;
	}

	/// <summary>
	/// ¿Se muestra el marcador de esta entrada en el área actual? (<c>Update</c>: con enlace y de esa área, o sin enlace y de otra.)
	/// </summary>
	public static bool ShowsMarker( EntryExit e, int currentArea ) =>
		e.Enabled && (e.Link != null && e.Area == currentArea || e.Link == null && e.Area != currentArea);

	/// <summary>
	/// A dónde lleva pasar por esta entrada (<c>TransitionStarted</c>: <c>ms_SpawnPoint</c> = el enlace o ella misma): posición de
	/// salida, rumbo en radianes del juego y área nueva.
	/// </summary>
	public static EntryExit Destination( EntryExit e ) => e.LinkedOrThis;

	/// <summary>
	/// Cruzar la entrada: como <c>TransitionStarted</c>, la mitad de destino recuerda por cuál se entró (<c>m_Link->m_Link = this</c>),
	/// así la salida de un interior compartido (Ammu-Nation, Burger Shot…) vuelve a la puerta correcta. Devuelve el destino.
	/// </summary>
	public static EntryExit Use( EntryExit e )
	{
		var d = e.LinkedOrThis;
		if ( e.Link != null ) d.Link = e;
		return d;
	}
}
