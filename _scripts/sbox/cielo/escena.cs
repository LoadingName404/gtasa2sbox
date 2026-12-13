// Tarea 02g: escena de prueba de hora, clima y cielo, en Play (Game.ActiveScene). No se guarda nada.
// Crea "Prueba 02g": una cámara alta (no principal) que hace de TheCamera del juego, GtaTimeOfDay con esa cámara y
// una fila de rascacielos de SF a 100–700 m para ver la niebla y la luz. Devuelve el id de la cámara.
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var scene = Game.ActiveScene;
foreach ( var old in scene.GetAllObjects( true ).Where( g => g.Name == "Prueba 02g" ).ToList() ) old.Destroy();

const float M = 39.3701f;
var root = new GameObject( true, "Prueba 02g" );
root.WorldPosition = new Vector3( 0, 0, 60 * M );

var camGo = new GameObject( root, true, "Cámara 02g" );
camGo.LocalPosition = Vector3.Zero;
var cam = camGo.AddComponent<CameraComponent>();
cam.IsMainCamera = false;
cam.FieldOfView = 80;
cam.ZNear = 10;

var tod = root.AddComponent<GtaSa.Mount.GtaTimeOfDay>();
tod.CameraOverride = cam;
tod.FreezeTime = true;

// Rascacielos en abanico delante de cada punto cardinal, a distancias crecientes.
var model = await Model.LoadAsync( "mount://gtasa/models/skyscrapn201.vmdl" );
var dirs = new[] { new Vector3( 1, 0, 0 ), new Vector3( 0, -1, 0 ), new Vector3( -1, 0, 0 ), new Vector3( 0, 1, 0 ) };
foreach ( var d in dirs )
{
	int i = 0;
	foreach ( var dist in new[] { 100f, 250f, 400f, 550f, 700f, 900f } )
	{
		var side = new Vector3( -d.y, d.x, 0 ) * ((i % 2 == 0 ? 1 : -1) * 60f * M);
		var go = new GameObject( root, true, $"edificio {dist} m" );
		go.WorldPosition = new Vector3( 0, 0, -20 * M ) + d * dist * M + side;
		go.AddComponent<ModelRenderer>().Model = model;
		i++;
	}
}
await Task.Delay( 500 );
return camGo.Id.ToString();
