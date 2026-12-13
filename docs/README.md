# Documentación técnica

| Archivo | Qué contiene |
|---|---|
| [../LECCIONES_NFSC.md](../LECCIONES_NFSC.md) | Cómo se hace un mount de s&box (heredado de nfsc2sbox) |
| [../LECCIONES_NFSMW.md](../LECCIONES_NFSMW.md) | Organización, render, red, rendimiento (heredado de nfsmw2s&box) |
| [referencias.md](referencias.md) | Repos y herramientas de la comunidad, verificados |
| [formatos.md](formatos.md) | IMG (01c), TXD (02a), DFF y ejes (02b), COL y superficies (02c), gta.dat/IDE/IPL (02d), timecyc.dat (02g), water.dat (02h), object.dat y Breakable PLG (02o); el resto según avancen las tareas. Formatos de GTA SA verificados |
| [ghidra.md](ghidra.md) | gta_sa.exe 1.0 US HOODLUM, gta_sa.pdb, nombres (PDB + gta-reversed), proyecto headless y volcado `re/gtasa_decomp/` (01d) |
| [borealis.md](borealis.md) | Escribir shaders para Borealis (módulo autónomo de Slang, combos, atributos de escena, compilar desde el mount); adaptado de nfsc2sbox (02f) |
| [shaders.md](shaders.md) | Shader del mundo: pipeline de edificios de GTA SA (prelight día/noche, luz de RW D3D9), alfa del juego, globales para la 02g, datos de `render-survey` (02f) |
| [cielo_clima.md](cielo_clima.md) | Hora, clima, luz, niebla y cielo: port de CClock, CWeather, CTimeCycle, coronas del sol y CClouds; componente `GtaTimeOfDay` y `gtasa_sky.shader` (02g) |
| [mapa.md](mapa.md) | Cómo está armado el mapa en s&box: escena `maps/sanandreas.scene` en la pantalla de mapas, spawn de Grove Street (ENEX `CARLS`), carga antes de soltar al jugador (`ISceneLoadingEvents.OnLoad`), reglas del juego para colocar instancias (área, rotación, `tobj`, LOD), streaming y LOD portados (`CRenderer`/`CStreaming`: sectores, `LinkLods`, edificios grandes, memoria de 50 MB) y medidas (02e) |
| [agua.md](agua.md) | Agua: port de `CWaterLevel` (nivel, olas, bloques), render de dos capas con `waterclear256`, desplazamiento de texturas, `GtaWater` y `gtasa_water.shader` (02h) |
| [luces_2dfx.md](luces_2dfx.md) | Luces 2DFX y coronas: `ProcessLightsForEntity`, `CCoronas`, horario día/noche, destellos, `GtaCoronas` y `GtaSaTool fx2d-census` (02i) |
| [interiores.md](interiores.md) | Interiores y entradas: áreas, `enex` (pares, destinos, marcadores), cambio de área del streamer, `GtaInteriors` y `GtaSaTool enex-census` (02j) |
| [vegetacion.md](vegetacion.md) | Hierba y objetos procedurales: plants.dat, procobj.dat, `srand(0)`, anillo de objetos, aproximaciones, `GtaPlants` y `GtaSaTool plants-census` (02l) |
| [objetos.md](objetos.md) | Objetos dinámicos y rompibles: `CObject` en s&box, golpes, daño, uproot, explosiones, pedazos (`BreakObject_c`), reaparición, unidades del paso de 1/50 s y aproximaciones (02o) |
