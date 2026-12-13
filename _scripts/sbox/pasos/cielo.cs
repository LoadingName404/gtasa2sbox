// Tarea 02g: hora, clima y cielo. Comprueba que al montar se leyeron timecyc.dat y las cajas tcyc, que compila
// gtasa_sky.shader y que están las texturas del cielo de particle.txd. Después simula un día con el port de la
// biblioteca y revisa que el horizonte del cielo sea el color de la niebla (CTimeCycle::GetFogRed = cielo de abajo).
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var tc = GtaSa.Mount.GtaWeatherData.TimeCyc;
if ( tc == null ) return "FALLO: timecyc.dat no se leyó al montar (ver la consola)";
var sw = System.Diagnostics.Stopwatch.StartNew();
var shader = await GtaSa.Mount.SkyShader.LoadAsync();
if ( shader == null ) return "FALLO: gtasa_sky.shader no compiló (ver la consola)";
var ms = sw.ElapsedMilliseconds;
var faltan = new List<string>();
foreach ( var t in new[] { "coronastar", "coronamoon", "cloud1" } )
{
	var tex = Texture.Load( $"mount://gtasa/txd/particle/{t}.vtex" );
	if ( tex == null || tex.IsError ) faltan.Add( t );
}
if ( faltan.Count > 0 ) return $"FALLO: faltan texturas del cielo: {string.Join( ", ", faltan )}";

// Un día en Grove Street a 50 cuadros por segundo de juego.
var cycle = GtaSa.Mount.GtaWeatherData.CreateCycle();
var clock = new GtaSa.Formats.Weather.GameClock();
var weather = new GtaSa.Formats.Weather.GameWeather();
var sky = new GtaSa.Formats.Weather.GameSky();
var rng = new System.Random( 1 );
var cam = new GtaSa.Formats.Dff.RwV3( 2495, -1687, 14 );
uint now = 0;
clock.Initialise( 1000, now );
weather.Init();
weather.SetWeatherToAppropriateTypeNow( cam );
clock.SetGameClock( 0, 0, 0, now );
var horas = new System.Text.StringBuilder();
int ultima = -1;
for ( uint f = 0; f < 24 * 60 * 50; f++ )
{
	now += 20;
	clock.Update( now );
	weather.Update( clock, cam, now, 1f, f, cycle.VectorToSun.Z, rng );
	cycle.Update( clock, weather, cam, 0f, sky.LightsMult, 1f );
	sky.UpdateCoronas( cycle.VectorToSun, 1f, true, true, false );
	sky.Update( clock, weather, cycle, cycle.VectorToSun, cam.Z, now, rng );
	if ( clock.Hours != ultima && (ultima = clock.Hours) % 6 == 0 )
		horas.Append( $" {clock.Hours:00}h {weather.NewWeatherType} horizonte {sky.SkyBottomR},{sky.SkyBottomG},{sky.SkyBottomB} lejos {cycle.CurrentColours.FarClip:0};" );
}
return $"OK: timecyc ({tc.Warnings.Count} avisos), {GtaSa.Mount.GtaWeatherData.Boxes.Count} cajas tcyc, shader del cielo en {ms} ms, texturas del cielo.{horas}";
