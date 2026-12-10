@echo off
rem Enlaza la biblioteca de formatos (src\GtaSaFormats\Formats) dentro del codigo del mount de s&box.
rem El mount compila todo lo que hay en sbox\gtasa_mount\Code, junctions incluidas. La junction esta en .gitignore.
set ROOT=%~dp0..
if exist "%ROOT%\sbox\gtasa_mount\Code\Formats" (
  echo Ya existe sbox\gtasa_mount\Code\Formats
  exit /b 0
)
mklink /J "%ROOT%\sbox\gtasa_mount\Code\Formats" "%ROOT%\src\GtaSaFormats\Formats"
