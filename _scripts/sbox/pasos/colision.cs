// Tarea 02c: colisión de los COL en el modelo + superficie del juego desde una traza.
// Por cada modelo de prueba: carga mount://gtasa/models/<modelo>.vmdl, lo pone en una escena aparte (no toca la del
// usuario) con ModelCollider y dispara trazas hacia abajo sobre el terreno, la caja o la esfera. Compara cada traza con lo
// que dice el COL leído por otro camino (biblioteca sobre el IMG): altura del impacto y superficie del juego
// (CollisionSurfaces.FromTrace). También comprueba que la colisión es de un solo lado (traza hacia arriba por debajo no
// debe tocar nada donde solo hay cara hacia arriba) y que una esfera física dejada caer se apoya sin atravesar.
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sb = new System.Text.StringBuilder();
var fallos = 0;
void Check( bool ok, string msg ) { if ( !ok ) fallos++; sb.AppendLine( (ok ? "OK    " : "FALLO ") + msg ); }

const string game = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas\";
const float M = 39.3701f;

GtaSa.Formats.Col.ColModel LoadCol( string colFile, string name )
{
	using var fs = System.IO.File.OpenRead( game + @"models\gta3.img" );
	using var img = new GtaSa.Formats.Img.ImgArchive( fs, true );
	return GtaSa.Formats.Col.ColFile.Parse( img.Read( colFile ) ).First( m => m.Name == name );
}

// Arma el modelo con Build (público) en vez de Model.Load: tras un hotload el mount sigue con los cargadores viejos
// (LECCIONES_NFSC.md §1.6). Es el mismo camino que usa DffModelLoader.Load, con la colisión leída del mismo IMG.
Model BuildModel( string name, GtaSa.Formats.Col.ColModel col )
{
	using var fs = System.IO.File.OpenRead( game + @"models\gta3.img" );
	using var img = new GtaSa.Formats.Img.ImgArchive( fs, true );
	var dff = GtaSa.Formats.Dff.DffFile.Parse( img.Read( name + ".dff" ) );
	return GtaSa.Mount.DffModelLoader.Build( dff, name, null, false, col );
}

// Altura (m) y material esperados del primer impacto de un rayo vertical en (x, y) metros, bajando (down) o subiendo.
(float z, int mat)? Expect( GtaSa.Formats.Col.ColModel col, float x, float y, bool down )
{
	float? bestZ = null; var bestMat = 0;
	void Cand( float z, int mat )
	{
		if ( bestZ == null || (down ? z > bestZ : z < bestZ) ) { bestZ = z; bestMat = mat; }
	}
	foreach ( var b in col.Boxes )
		if ( x >= b.Min.X && x <= b.Max.X && y >= b.Min.Y && y <= b.Max.Y ) Cand( down ? b.Max.Z : b.Min.Z, b.Surface.Material );
	foreach ( var s in col.Spheres )
	{
		var d2 = (x - s.Center.X) * (x - s.Center.X) + (y - s.Center.Y) * (y - s.Center.Y);
		if ( d2 <= s.Radius * s.Radius ) { var h = MathF.Sqrt( s.Radius * s.Radius - d2 ); Cand( down ? s.Center.Z + h : s.Center.Z - h, s.Surface.Material ); }
	}
	foreach ( var t in col.Triangles )
	{
		var a = col.Vertices[t.A]; var b = col.Vertices[t.B]; var c = col.Vertices[t.C];
		var n = GtaSa.Formats.Dff.RwV3.Cross( c - a, b - a ); // normal del juego: lado sólido
		if ( down ? n.Z <= 0 : n.Z >= 0 ) continue;          // solo las caras que miran al rayo
		float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
		if ( MathF.Abs( d ) < 1e-9f ) continue;
		var l1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d;
		var l2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d;
		var l3 = 1 - l1 - l2;
		const float eps = 1e-4f;
		if ( l1 < eps || l2 < eps || l3 < eps ) continue; // lejos de los bordes (el rayo no cae justo en una arista)
		Cand( l1 * a.Z + l2 * b.Z + l3 * c.Z, t.Material );
	}
	return bestZ == null ? null : (bestZ.Value, bestMat);
}

{
	var pruebas = new (string colFile, string modelo, string que)[]
	{
		( "countn2_1.col", "ne_bit_02", "terreno (malla, 71 triángulos)" ),
		( "countn2_1.col", "des_studgrnd", "suelo con grupos de caras (malla + 5 cajas)" ),
		( "countn2_1.col", "desn2_tsblock", "bloque de 9 cajas" ),
	};
	foreach ( var (colFile, modelo, que) in pruebas )
	{
		var col = LoadCol( colFile, modelo );
		var model = BuildModel( modelo, col );
		if ( model == null || model.IsError ) { Check( false, $"{modelo}: el modelo no cargó" ); continue; }
		Check( model.Physics != null, $"{modelo} ({que}): tiene física" );

		var scene = new Scene();
		using var push = scene.Push();
		var go = new GameObject( true, modelo );
		go.Components.Create<ModelCollider>().Model = model;

		var puntos = new System.Collections.Generic.List<(float x, float y)>();
		foreach ( var b in col.Boxes ) puntos.Add( ((b.Min.X + b.Max.X) / 2, (b.Min.Y + b.Max.Y) / 2) );
		const int n = 14;
		for ( var i = 0; i < n; i++ )
			for ( var j = 0; j < n; j++ )
				puntos.Add( (col.BoundsMin.X + (col.BoundsMax.X - col.BoundsMin.X) * (i + 0.37f) / n, col.BoundsMin.Y + (col.BoundsMax.Y - col.BoundsMin.Y) * (j + 0.61f) / n) );

		int esperados = 0, golpes = 0, zOk = 0, supOk = 0, soloArriba = 0, arribaFalsos = 0, sinTabla = 0;
		var detalle = new System.Text.StringBuilder();
		foreach ( var (x, y) in puntos )
		{
			var down = Expect( col, x, y, true );
			if ( down == null ) continue;
			esperados++;
			var top = col.BoundsMax.Z * M + 100;
			var tr = scene.Trace.Ray( new Vector3( x * M, y * M, top ), new Vector3( x * M, y * M, col.BoundsMin.Z * M - 100 ) ).Run();
			if ( !tr.Hit ) { if ( detalle.Length < 300 ) detalle.Append( $" [sin impacto en {x:0.0},{y:0.0}]" ); continue; }
			golpes++;
			if ( MathF.Abs( tr.HitPosition.z / M - down.Value.z ) < 0.02f ) zOk++;
			else if ( detalle.Length < 300 ) detalle.Append( $" [z {tr.HitPosition.z / M:0.00} ≠ {down.Value.z:0.00} en {x:0.0},{y:0.0}]" );
			var hit = GtaSa.Mount.CollisionSurfaces.FromTrace( tr );
			if ( hit == null ) sinTabla++;
			else if ( hit.Value.Material == down.Value.mat ) supOk++;
			else if ( detalle.Length < 300 ) detalle.Append( $" [mat {hit.Value.Material} ≠ {down.Value.mat}]" );

			// Un solo lado: por debajo, el rayo hacia arriba solo debe tocar donde haya una cara que mire hacia abajo.
			var up = Expect( col, x, y, false );
			var trUp = scene.Trace.Ray( new Vector3( x * M, y * M, col.BoundsMin.Z * M - 100 ), new Vector3( x * M, y * M, top ) ).Run();
			if ( up == null ) { soloArriba++; if ( trUp.Hit ) arribaFalsos++; }
		}
		Check( esperados > 0 && golpes == esperados, $"{modelo}: {golpes}/{esperados} rayos hacia abajo impactan{detalle}" );
		Check( zOk == golpes, $"{modelo}: altura del impacto igual a la del COL en {zOk}/{golpes}" );
		Check( supOk == golpes && sinTabla == 0, $"{modelo}: superficie del juego correcta en {supOk}/{golpes} trazas ({sinTabla} sin tabla)" );
		Check( arribaFalsos == 0, $"{modelo}: un solo lado: {arribaFalsos}/{soloArriba} rayos hacia arriba tocaron donde no hay cara hacia abajo" );
	}

	// Esferas del COL (como mallas): un modelo "solo esferas" de levelxre.col que tenga DFF.
	{
		using var fs = System.IO.File.OpenRead( game + @"models\gta3.img" );
		using var img = new GtaSa.Formats.Img.ImgArchive( fs, true );
		var todos = GtaSa.Formats.Col.ColFile.Parse( img.Read( "levelxre.col" ) );
		GtaSa.Formats.Col.ColModel elegido = null; Model modeloEsfera = null;
		foreach ( var m in todos.Where( m => m.Spheres.Length > 0 && m.Triangles.Length == 0 && m.Boxes.Length == 0 ) )
		{
			var mod = BuildModel( m.Name.ToLowerInvariant(), m );
			if ( mod != null && !mod.IsError ) { elegido = m; modeloEsfera = mod; break; }
		}
		if ( elegido == null ) sb.AppendLine( "AVISO no se encontró un modelo solo con esferas y DFF en levelxre.col" );
		else
		{
			var scene = new Scene();
			using var push = scene.Push();
			var go = new GameObject( true, elegido.Name );
			go.Components.Create<ModelCollider>().Model = modeloEsfera;
			int golpes = 0, supOk = 0, zOk = 0;
			foreach ( var s in elegido.Spheres )
			{
				// Con esferas solapadas manda la de más arriba: se compara con lo que dice el COL (Expect) en el centro.
				var esp = Expect( elegido, s.Center.X, s.Center.Y, true );
				var tr = scene.Trace.Ray( new Vector3( s.Center.X * M, s.Center.Y * M, (s.Center.Z + s.Radius) * M + 100 ), new Vector3( s.Center.X * M, s.Center.Y * M, (s.Center.Z - s.Radius) * M - 100 ) ).Run();
				if ( !tr.Hit || esp == null ) continue;
				golpes++;
				// icosfera inscrita: el impacto cae entre ~0,90 r y r por debajo de la cima de la esfera del COL
				var h = esp.Value.z - tr.HitPosition.z / M;
				if ( h >= -0.01f && h <= 0.1f * s.Radius + 0.01f ) zOk++;
				var hit = GtaSa.Mount.CollisionSurfaces.FromTrace( tr );
				if ( hit != null && hit.Value.Material == esp.Value.mat ) supOk++;
			}
			Check( golpes == elegido.Spheres.Length && zOk == golpes && supOk == golpes, $"{elegido.Name}: esferas del COL como malla: {golpes}/{elegido.Spheres.Length} impactos, altura {zOk}, superficie {supOk}" );
		}
	}

	// Cuerpo físico encima: bolas de 16 pulgadas caen sobre el terreno (y sobre un suelo plano), ruedan y se apoyan sin atravesarlo.
	// La altura se mide contra el suelo que tienen debajo al final (ignorando la bola). Pasados unos segundos una bola puede haber
	// rodado fuera del borde de la pieza (terreno con acantilados): eso no cuenta como atravesar; atravesar es quedar
	// por debajo del suelo que se ve desde arriba. En el suelo plano (des_studgrnd) todas deben quedar apoyadas; en el terreno
	// (ne_bit_02, con cuestas y acantilados) basta una y que ninguna quede hundida.
	foreach ( var modelo in new[] { "ne_bit_02", "des_studgrnd" } )
	{
		var col = LoadCol( "countn2_1.col", modelo );
		var model = BuildModel( modelo, col );
		var scene = new Scene();
		using var push = scene.Push();
		var suelo = new GameObject( true, "suelo" );
		var mc = suelo.Components.Create<ModelCollider>(); mc.Model = model; mc.Static = true;
		var bolas = new System.Collections.Generic.List<Rigidbody>();
		// Cuatro puntos con suelo, repartidos por la pieza (los primeros de una rejilla 9×9 que tienen cara hacia arriba).
		for ( var k = 0; k < 81 && bolas.Count < 4; k += 13 )
		{
			var x = (col.BoundsMin.X + (col.BoundsMax.X - col.BoundsMin.X) * ((k % 9) + 0.5f) / 9f) * M; var y = (col.BoundsMin.Y + (col.BoundsMax.Y - col.BoundsMin.Y) * ((k / 9) + 0.5f) / 9f) * M;
			var tr = scene.Trace.Ray( new Vector3( x, y, 90000 ), new Vector3( x, y, -90000 ) ).Run();
			if ( !tr.Hit ) continue;
			var b = new GameObject( true, "bola" ) { WorldPosition = new Vector3( x, y, tr.HitPosition.z + 60 ) };
			b.Components.Create<SphereCollider>().Radius = 16;
			bolas.Add( b.Components.Create<Rigidbody>() );
		}
		for ( var i = 0; i < 200; i++ ) scene.PhysicsWorld.Step( 1f / 60f );
		int apoyadas = 0, hundidas = 0; var det = new System.Text.StringBuilder();
		foreach ( var rb in bolas )
		{
			var pos = rb.PhysicsBody.Position;
			var g = scene.Trace.Ray( pos + Vector3.Up * 20000, pos + Vector3.Down * 20000 ).IgnoreGameObject( rb.GameObject ).Run();
			var h = g.Hit ? pos.z - g.HitPosition.z : float.NaN;
			det.Append( $" {h:0.0}" );
			if ( g.Hit && h > 8 && h < 40 ) apoyadas++;     // ~ el radio (en una pendiente puede estar un poco más arriba)
			else if ( g.Hit && h <= 8 ) hundidas++;          // por debajo del suelo que ve el rayo: lo atravesó
		}
		Check( bolas.Count > 0 && hundidas == 0 && (modelo == "des_studgrnd" ? apoyadas == bolas.Count : apoyadas >= 1), $"{modelo}: {apoyadas}/{bolas.Count} esferas físicas apoyadas, {hundidas} hundidas (altura sobre el suelo de abajo, radio 16):{det}" );
	}
}
return (fallos == 0 ? "OK" : "FALLO") + $": {fallos} fallos\n" + sb;
