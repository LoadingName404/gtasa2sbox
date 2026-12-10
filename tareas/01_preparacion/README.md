# 01 · Preparación

Cimientos del proyecto: referencias, mount visible, primer lector, Ghidra, prueba de humo y Qwen. Cuando esté
hecha, el resto de las categorías puede empezar sin trabas.

| Subtarea | Tema | Modelo / esfuerzo | Depende de | Estado |
|---|---|---|---|---|
| [01a](01a_referencias.md) | Repos y herramientas de la comunidad | sonnet / low | — | Hecha: repos clonados (11); sin herramientas binarias por ahora |
| [01b](01b_mount_minimo.md) | Mount visible en s&box (junctions, log de montaje) | sonnet / low | — | Esqueleto creado; faltan las junctions del usuario |
| [01c](01c_img.md) | Lector IMG v2 + `GtaSaTool img-list`, validado | sonnet / medium | — | Hecha |
| [01d](01d_ghidra.md) | Ghidra de `gta_sa.exe` 1.0 US, una función por archivo + índice | opus / medium | 01a | Hecha: 1.0 US HOODLUM, PDB + gta-reversed, `re/gtasa_decomp/` |
| [01e](01e_prueba_humo.md) | Prueba de humo por script (montar y reportar avisos) | sonnet / medium | 01b | Hecho (monta gtasa; pasos 02x pendientes) |
| [01f](01f_qwen.md) | Ejecutor de Qwen adaptado a este proyecto | sonnet / low | — | Hecha |

## Orden
01b (necesita las junctions) y 01c pueden ir ya y en paralelo; 01d en cualquier momento; 01e cuando 01b monte.
01f solo si se va a usar Qwen en la categoría 02.
