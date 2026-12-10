# gtasa2sbox: mount de GTA San Andreas para s&box

*A [s&box](https://sbox.game) mount that reads Grand Theft Auto: San Andreas (PC) game files at runtime, so its map,
models, textures and collision can be used inside s&box Sandbox. No game assets are included: you need your own
copy of the game.*

Mount de **Grand Theft Auto: San Andreas (PC)** para **s&box** (Source 2, C#). Lee en tiempo real los archivos de la
instalación del jugador y los registra como recursos del motor (`mount://gtasa/...`). El objetivo es jugar
**Sandbox** con contenido de GTA SA: el mapa de San Andreas como mapa de Sandbox, y vehículos, peds, armas y objetos
como entidades del menú. No es un modo de juego ni una recreación de GTA SA.

> Proyecto personal sin afiliación con Rockstar Games ni Take-Two. **No contiene ni redistribuye assets del juego**:
> todo se lee de la copia legítima del usuario (versión de Steam, AppID 12120).

## Estado

| Parte | Estado |
|---|---|
| Lector IMG v2 (`gta3.img`, `gta_int.img`…) | Hecho, validado contra DragonFF |
| Texturas TXD (DXT, paletizadas, mips) | Hecho: 3 720 TXD y 32 234 texturas sin errores; cargan en s&box |
| Modelos DFF (geometría, materiales, prelight, 2DFX) | Hecho; cargan en s&box |
| Colisión COL (COLL/COL2/COL3) y superficies | Hecho |
| `gta.dat`, IDE, IPL de texto y binarios | Hecho |
| Escena del mapa con streaming y LOD | En curso |
| Shader del mundo, hora y clima, agua, luces | Pendiente |
| Vehículos, peds, armas | Después del mapa |

El detalle técnico está en [BITACORA.md](BITACORA.md) y el plan en [PLAN.md](PLAN.md).

## Cómo está hecho

```
src/GtaSaFormats/   Biblioteca C# de formatos (IMG, RW, TXD, DFF, COL, IDE, IPL…), sin dependencias
src/GtaSaTool/      Consola para volcar y validar cada formato contra toda la instalación
sbox/gtasa_mount/   Proyecto de s&box tipo "mount": cargadores de texturas, modelos y colisión
_scripts/           Validación contra herramientas de la comunidad, Ghidra, prueba de humo del editor
docs/               Documentación de formatos y referencias
tareas/             Trabajo dividido en tareas por categoría
```

- **Un solo lector por formato**, compartido por el mount y la consola. Cumple la lista blanca de s&box: sin
  `System.IO.File`, `unsafe` ni P/Invoke.
- **Cada lector se valida** recorriendo toda la instalación y comparando con herramientas de la comunidad (DragonFF,
  librw).
- **Se porta el comportamiento del juego** a partir de la ingeniería inversa de la comunidad (gta-reversed, re3/reVC,
  plugin-sdk) y de Ghidra, en lugar de inventarlo.
- La carga es perezosa: al montar solo se leen índices, y cada recurso se arma la primera vez que se pide.

## Uso (desarrollo)

Requisitos: s&box, GTA San Andreas de Steam y el SDK de .NET.

```powershell
# Biblioteca y consola
dotnet build src/GtaSaTool -c Release
dotnet run --project src/GtaSaTool -c Release -- info

# Enlazar el mount en s&box (como administrador) y la biblioteca dentro del mount
cmd /c mklink /J "C:\Program Files (x86)\Steam\steamapps\common\sbox\mounts\gtasa" "<ruta del repo>\sbox\gtasa_mount"
cmd /c _scripts\link_formats.bat
```

Los repositorios de referencia se clonan con `bash _scripts/clone_all.sh` en `references/`, que no se versiona.

## Créditos

Documentación y código de la comunidad usados como referencia: [gta-reversed](https://github.com/gta-reversed/gta-reversed),
[librw](https://github.com/aap/librw), [DragonFF](https://github.com/Parik27/DragonFF),
[plugin-sdk](https://github.com/DK22Pac/plugin-sdk), [SanAndreasUnity](https://github.com/in0finite/SanAndreasUnity),
[openrw](https://github.com/rwengine/openrw), la wiki de GTAMods y los mounts oficiales de Facepunch.
