# Prompt para Perplexity

Copiar el bloque de abajo tal cual. Conviene usar el modo de investigación profunda (Deep Research / Pro).
Pegar la respuesta en `research/perplexity_referencias.md` y seguir con `tareas/01_preparacion/01a_referencias.md`.

---

```
Estoy haciendo un "mount" de GTA San Andreas (PC) para el motor s&box (Source 2, C#). El mount lee EN TIEMPO REAL
los archivos originales de la instalación del jugador (versión de Steam, AppID 12120, la actual con gta-sa.exe, no
la Definitive Edition) y los convierte en recursos del motor: texturas, modelos, colisiones, mapa, vehículos, peds,
animaciones y sonido. Todo el código lo escribo yo en C# (sin dependencias nativas, sin unsafe, sin P/Invoke), así
que busco REFERENCIAS para portar y VALIDAR mis lectores, no librerías para enlazar.

También quiero portar la lógica del juego 1:1 (manejo de vehículos de handling.cfg, streaming del mapa, ciclo de
tiempo/clima, animación de peds), así que me interesa ingeniería inversa del ejecutable.

Necesito una lista CONCRETA y VERIFICADA (con URL de GitHub o de descarga, estado de mantenimiento, último commit o
versión, y licencia) de repositorios y herramientas, agrupada así:

1. Ingeniería inversa del ejecutable
   - gta-reversed (gta-reversed-modern u otro fork activo): qué versión de gta_sa.exe cubre (1.0 US Hoodlum/compact),
     cuánto está reversado, y dónde están CAutomobile, cHandlingDataMgr, CStreaming, CTimeCycle, CAnimManager,
     CFileLoader, CColStore, CVisibilityPlugins.
   - Bases de datos de símbolos/IDB/Ghidra para gta_sa.exe 1.0 US (plugin-sdk, "gtasa idb", etc.).
   - Cómo identificar exactamente un gta_sa.exe 1.0 US (tamaño y hash MD5/SHA1 conocidos; el mío pesa
     14 383 616 bytes, md5 2b5066bd4097ac2944ce6a9cf8fe5677) y qué diferencias tiene la versión de Steam
     (gta-sa.exe ~5.9 MB) en ejecutable y en datos (gta3.img, audio, IPL).

2. Reimplementaciones y proyectos de código abierto del mismo motor (como referencia de lógica y formatos)
   - re3 / reVC (GTA III / Vice City) y cualquier equivalente parcial para SA; librw (RenderWare abierto).
   - OpenRW, gta-sa en Unity/Unreal/Godot (ej. SanAndreasUnity), lectores de mapas, visores web.
   - plugin-sdk (DK22Pac) y su documentación de estructuras.

3. Documentación de formatos (lo más completa y fiable posible)
   - IMG v2, TXD (incl. PAL4/PAL8, DXT, formatos raster de PC), DFF (frames, geometry, materiales, skin plugin,
     prelight diurno/nocturno "night vertex colors", 2DFX, breakable, extra vert colour, reflection material,
     specular material, UV animation), COL (COLL/COL2/COL3, shadow mesh), IDE, IPL de texto y binarios (bnry
     dentro de gta3.img), IFP (ANP3), timecyc.dat, handling.cfg, carcols.dat, vehicles.ide, weapon.dat,
     surfinfo.dat, water.dat, paths/nodes*.dat, info.zon/map.zon, popcycle.dat, effects.fxp, audio SFX (bancos de
     audio/SFX, BankLkup.dat, PakFiles.dat) y streams de radio (formato en la versión de Steam).
   - GTAMods wiki, GTAForums, Rockstar/RenderWare docs, repos de "rwdocs", "gtamodding".

4. Librerías/lectores de código abierto para VALIDAR mis parsers (C#, C++, Python, Rust, JS da igual)
   - Lectores IMG/TXD/DFF/COL/IFP/IPL en C# (p. ej. los de SanAndreasUnity, GTA Tools .NET), Python
     (dragonff, gtaLib), Rust, etc.
   - Exportadores e importadores para Blender (DragonFF, GTA Tools for Blender) y 3ds Max (Kam's scripts) que
     documenten bien DFF/COL/IFP.

5. Herramientas de escritorio para inspeccionar y comparar (solo lectura)
   - Gestores de IMG (Fastman92 IMG Console, IMG Tool, Alci's IMG Editor, Crazy IMG Editor), editores de TXD
     (Magic.TXD, TXD Workshop), visores de DFF (RW Analyze, Magic.TXD, Kam's), editores de COL (Coll Editor II,
     Steve-M ColEditor), MED (Map Editor), editores de handling, editores de IFP/animaciones, extractores de audio
     (SAAT – San Andreas Audio Toolkit, alci's SFX extractor). Indicar cuáles siguen descargables y desde dónde
     de forma legítima (GTAForums, GTAInside, GitHub releases, mixmods).

6. Sistemas concretos del juego ya documentados o portados por la comunidad
   - Manejo/física de vehículos de SA explicado (handling.cfg campo por campo, cómo lo usa CAutomobile::ProcessControl).
   - Streaming del mapa (CStreaming, sectores, LOD, draw distance, IPL binarios de stream).
   - Ciclo de tiempo y clima (CTimeCycle, CWeather), agua (CWaterLevel), cielo, coronas y 2DFX.
   - Sistema de animación de peds (CAnimManager, grupos de animgrp.dat, blend) y skinning.
   - Audio (CAudioEngine, bancos SFX, radio).

Para cada entrada dame: nombre, URL exacta, qué contiene, qué parte de mi proyecto ayuda (formato o sistema),
lenguaje, licencia, si está activo, y si cubre SA PC 1.0, la versión de Steam o ambas. Prioriza lo que esté en
GitHub y se pueda clonar. Marca claramente lo que NO pudiste verificar. Al final, propón un top 10 ordenado por
utilidad para empezar (lector IMG → TXD → DFF → COL → IDE/IPL → handling → IFP → audio), y advierte de
repositorios abandonados, forks rotos o descargas con malware conocido.
```
