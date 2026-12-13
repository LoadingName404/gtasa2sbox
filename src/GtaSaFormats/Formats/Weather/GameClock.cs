using System;

namespace GtaSa.Formats.Weather;

/// <summary>
/// Reloj del juego: port de <c>CClock</c> (gta-reversed <c>Clock.cpp</c>, 0x52CD90…0x52D150). Un minuto de juego dura
/// <see cref="MillisecondsPerGameMinute"/> ms (el juego usa 1000: <c>CGame::Initialise</c> llama
/// <c>CClock::Initialise(1000)</c>). Como el juego, <see cref="Update"/> avanza como mucho un minuto por llamada (si se
/// atrasa, se pone al día en los cuadros siguientes) y los segundos salen del tiempo desde el último tic.
/// El tiempo real se pasa en milisegundos (<c>CTimer::GetTimeInMS</c>); el reloj no lee ningún temporizador.
/// </summary>
public sealed class GameClock
{
	/// <summary><c>CClock::daysInMonth</c> (0x8CCF24): febrero con 29.</summary>
	public static readonly byte[] DaysInMonth = { 31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

	public uint MillisecondsPerGameMinute = 1000;
	public byte Month = 1, Days = 1, Hours = 12, Minutes;
	public ushort Seconds;
	/// <summary>Día de la semana, 1–7 (el juego empieza en 4).</summary>
	public byte CurrentDay = 4;
	public uint LastClockTick;
	/// <summary>Reloj parado (como <c>gbFreezeTime</c> de gta-reversed o el truco de detener el reloj).</summary>
	public bool Frozen;

	/// <summary><c>CClock::Initialise</c> (0x52CD90): 1 de enero, 12:00.</summary>
	public void Initialise( uint millisecondsPerGameMinute, uint nowMs )
	{
		MillisecondsPerGameMinute = millisecondsPerGameMinute;
		Month = 1;
		Days = 1;
		LastClockTick = nowMs;
		Hours = 12;
		Minutes = 0;
		Seconds = 0;
		CurrentDay = 4;
	}

	/// <summary><c>CClock::Update</c> (0x52CF10).</summary>
	public void Update( uint nowMs )
	{
		if ( MillisecondsPerGameMinute == 0 ) MillisecondsPerGameMinute = 1;
		if ( Frozen )
			LastClockTick = nowMs;
		else if ( MillisecondsPerGameMinute < unchecked( nowMs - LastClockTick ) )
		{
			Minutes++;
			LastClockTick = unchecked( LastClockTick + MillisecondsPerGameMinute );
			if ( Minutes >= 60 )
			{
				Minutes = 0;
				Hours++;
				if ( Hours >= 24 )
				{
					Hours = 0;
					Days++;
					CurrentDay = (byte)(CurrentDay == 7 ? 1 : CurrentDay + 1);
					if ( Days >= DaysInMonth[Month - 1] )
					{
						Days = 1;
						if ( ++Month > 12 ) Month = 1;
					}
				}
			}
		}
		Seconds = unchecked( (ushort)(unchecked( nowMs - LastClockTick ) * 60u / MillisecondsPerGameMinute) );
	}

	/// <summary><c>CClock::SetGameClock</c> (0x52D150).</summary>
	public void SetGameClock( byte hours, byte minutes, byte day, uint nowMs )
	{
		LastClockTick = nowMs;
		Hours = hours;
		Minutes = minutes;
		if ( day != 0 )
		{
			CurrentDay = day;
			Days++;
		}
		Seconds = 0;
		NormaliseGameClock();
	}

	/// <summary><c>CClock::NormaliseGameClock</c> (0x52CDE0).</summary>
	public void NormaliseGameClock()
	{
		if ( Seconds >= 60 )
		{
			Minutes = (byte)(Minutes + Seconds / 60);
			Seconds %= 60;
		}
		if ( Minutes >= 60 )
		{
			Hours = (byte)(Hours + Minutes / 60);
			Minutes %= 60;
		}
		if ( Hours >= 24 )
		{
			Days = (byte)(Days + Hours / 24);
			Hours %= 24;
		}
		if ( Days > 31 )
		{
			Days = 1;
			Month++;
		}
		if ( Month > 12 ) Month = 1;
	}

	/// <summary><c>CClock::GetIsTimeInRange</c> (0x52CEE0): hora en [from, to), con vuelta por medianoche.</summary>
	public bool IsTimeInRange( byte from, byte to ) => from > to ? Hours >= from || Hours < to : Hours >= from && Hours < to;

	/// <summary><c>CClock::GetMinutesToday</c> (0x55F470).</summary>
	public float MinutesToday => Minutes + 60f * Hours + Seconds / 60f;

	/// <summary><c>CClock::GetHoursToday</c>.</summary>
	public float HoursToday => Minutes / 60f + Seconds / 3600f + Hours;
}
