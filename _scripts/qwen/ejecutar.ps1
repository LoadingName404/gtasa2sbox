# Ejecutor de tareas `modelo: qwen` (Ollama local). Genérico: todo sale del encabezado de la tarea.
#
# Uso:
#   powershell -ExecutionPolicy Bypass -File _scripts/qwen/ejecutar.ps1 tareas/02_mapa/02n_xxx.md
#
# Encabezado de la tarea (entre las dos primeras líneas '---'):
#   modelo: qwen            (si no es qwen, se niega)
#   destino: ruta/relativa/a/la/raiz/del/repo   (UN archivo)
#   plantillas: [ruta1, ruta2]                  (se pegan como referencia)
#   verificar: json | compilar | ninguno   (compilar = dotnet build de src/GtaSaFormats/GtaSaFormats.csproj)
# Al modelo solo le llega el cuerpo hasta la siguiente línea '---' (lo de abajo son notas del supervisor).
# Deja: _scripts/qwen/respuestas/<tarea>.md y _scripts/qwen/reportes/<tarea>.json. Código de salida 0 = ok, 1 = fallo.

param(
	[Parameter(Mandatory = $true)][string]$Tarea,
	[int]$MaxIntentos = 3,
	[string]$Modelo = 'qwen-gtasa',
	[string]$ModeloBase = 'qwen2.5-coder:7b'
)

$ErrorActionPreference = 'Stop'
$qwenDir = $PSScriptRoot
$raiz = (Resolve-Path (Join-Path $qwenDir '..\..')).Path
$proyecto = Join-Path $raiz 'src\GtaSaFormats\GtaSaFormats.csproj'
$utf8 = New-Object Text.UTF8Encoding $false
$ollama = 'http://localhost:11434'

function Read-Utf8($p) { [IO.File]::ReadAllText($p, [Text.Encoding]::UTF8) }
function Write-Utf8($p, $t) { [IO.File]::WriteAllText($p, $t, $utf8) }

function Fallo($msg) {
	Write-Host "ERROR: $msg" -ForegroundColor Red
	exit 1
}

# ---------- 1. Leer la tarea ----------
$tareaPath = if ([IO.Path]::IsPathRooted($Tarea)) { $Tarea } else { Join-Path $raiz $Tarea }
if (-not (Test-Path $tareaPath)) { Fallo "No existe la tarea: $tareaPath" }
$nombre = [IO.Path]::GetFileNameWithoutExtension($tareaPath)
$crudo = (Read-Utf8 $tareaPath) -replace "`r`n", "`n"

if (-not $crudo.StartsWith("---`n")) { Fallo 'La tarea no empieza con el encabezado ---' }
$fin = $crudo.IndexOf("`n---`n", 4)
if ($fin -lt 0) { Fallo 'El encabezado no se cierra con ---' }
$encabezado = $crudo.Substring(4, $fin - 4)
$resto = $crudo.Substring($fin + 5)

$campos = @{}
foreach ($l in ($encabezado -split "`n")) {
	if ($l -match '^\s*([A-Za-z_]+)\s*:\s*(.*?)\s*$') {
		$v = $Matches[2] -replace '\s+#.*$', ''
		$campos[$Matches[1]] = $v.Trim()
	}
}
function Lista($v) {
	if (-not $v) { return @() }
	return @($v.Trim('[', ']') -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
}

if ($campos['modelo'] -ne 'qwen') {
	Fallo "La tarea dice modelo: '$($campos['modelo'])'. Este ejecutor solo corre tareas con modelo: qwen."
}
$destinoRel = $campos['destino']
if (-not $destinoRel -or $destinoRel.StartsWith('(')) {
	Fallo "Falta 'destino' en el encabezado (el supervisor debe completarlo antes de lanzar)."
}
$destino = Join-Path $raiz $destinoRel
$verificar = if ($campos['verificar']) { $campos['verificar'] } else { 'ninguno' }
if (@('json', 'compilar', 'ninguno') -notcontains $verificar) { Fallo "verificar desconocido: '$verificar'" }
$plantillas = Lista $campos['plantillas']

# Cuerpo para el modelo: hasta la siguiente línea '---', sin el aviso "> **ALTO:**".
$fin2 = $resto.IndexOf("`n---`n")
$cuerpo = if ($fin2 -ge 0) { $resto.Substring(0, $fin2) } else { $resto }
$cuerpo = (($cuerpo -split "`n") | Where-Object { $_ -notmatch '^>' }) -join "`n"
$cuerpo = $cuerpo.Trim()

$prompt = "$cuerpo`n`nArchivo a producir: $destinoRel"
foreach ($pl in $plantillas) {
	$pp = Join-Path $raiz $pl
	if (-not (Test-Path $pp)) { Fallo "No existe la plantilla: $pl" }
	$ext = [IO.Path]::GetExtension($pp).TrimStart('.')
	$prompt += "`n`n## Plantilla: $pl`n`n``````$ext`n$((Read-Utf8 $pp).TrimEnd())`n``````"
}

# ---------- 2. Ollama ----------
try { $tags = Invoke-RestMethod -Uri "$ollama/api/tags" -TimeoutSec 10 }
catch { Fallo 'Ollama no responde en localhost:11434 (¿está corriendo?).' }
$nombres = @($tags.models | ForEach-Object { $_.name })
$tieneModelo = ($nombres -contains $Modelo) -or ($nombres -contains "${Modelo}:latest")
$mensajes = New-Object System.Collections.ArrayList
if ($tieneModelo) {
	$modeloUsado = $Modelo
} else {
	if (-not (($nombres -contains $ModeloBase))) { Fallo "No están ni '$Modelo' ni '$ModeloBase' en Ollama." }
	$modeloUsado = $ModeloBase
	Write-Host "Modelo '$Modelo' no creado: uso $ModeloBase con _scripts/qwen/contexto.txt como system." -ForegroundColor Yellow
	[void]$mensajes.Add(@{ role = 'system'; content = (Read-Utf8 (Join-Path $qwenDir 'contexto.txt')) })
}
[void]$mensajes.Add(@{ role = 'user'; content = $prompt })

function Invoke-Qwen {
	$body = @{
		model      = $modeloUsado
		messages   = @($mensajes)
		stream     = $false
		keep_alive = '1m'
		options    = @{ num_ctx = 8192; temperature = 0.2 }
	} | ConvertTo-Json -Depth 6
	$bytes = [Text.Encoding]::UTF8.GetBytes($body)
	$resp = Invoke-WebRequest -Uri "$ollama/api/chat" -Method Post -Body $bytes `
		-ContentType 'application/json; charset=utf-8' -UseBasicParsing -TimeoutSec 900
	$j = [Text.Encoding]::UTF8.GetString($resp.RawContentStream.ToArray()) | ConvertFrom-Json
	return [string]$j.message.content
}

function Get-Bloque($texto) {
	$m = [regex]::Matches($texto, '```[^\r\n]*\r?\n(.*?)```', 'Singleline')
	if ($m.Count -eq 0) { return $null }
	# El más largo: si el modelo mete un bloque de ejemplo, el archivo es el grande.
	$best = $m | Sort-Object { $_.Groups[1].Value.Length } -Descending | Select-Object -First 1
	return $best.Groups[1].Value.TrimEnd()
}

# ---------- 3. Verificación ----------
function Test-Contenido($contenido) {
	# Devuelve $null si está bien, o el texto del error.
	if ($verificar -eq 'json') {
		try { $null = $contenido | ConvertFrom-Json; return $null }
		catch { return "El JSON no es válido: $($_.Exception.Message)" }
	}
	if ($verificar -eq 'compilar') {
		$out = & dotnet build $proyecto --nologo -v q -clp:NoSummary 2>&1 | Out-String
		if ($LASTEXITCODE -ne 0) {
			$errs = ($out -split "`n" | Where-Object { $_ -match 'error ' } | Select-Object -Unique) -join "`n"
			if (-not $errs) { $errs = $out }
			return "dotnet build falló:`n$errs"
		}
		# Lista blanca de s&box: patrones prohibidos en el archivo escrito.
		$prohibidos = 'System\.IO\.File\b|\bunsafe\b|DllImport|\.Clone\s*\('
		if ($contenido -match $prohibidos) { return "El archivo usa algo prohibido por la lista blanca de s&box ($($Matches[0]))." }
	}
	return $null
}

# ---------- 4. Bucle ----------
New-Item -ItemType Directory -Force (Join-Path $qwenDir 'respuestas'), (Join-Path $qwenDir 'reportes') | Out-Null
$reporte = [ordered]@{ tarea = $nombre; destino = $destinoRel; modelo = $modeloUsado; verificar = $verificar; ok = $false; intentos = 0; errores = @(); segundos = 0 }
$sw = [Diagnostics.Stopwatch]::StartNew()

$bak = "$destino.bak"
$existia = Test-Path $destino
if ($existia) { Copy-Item $destino $bak -Force }
New-Item -ItemType Directory -Force (Split-Path $destino) | Out-Null

$todas = ''
for ($n = 1; $n -le $MaxIntentos; $n++) {
	$reporte.intentos = $n
	Write-Host "Intento $n/$MaxIntentos con $modeloUsado..." -ForegroundColor Cyan
	$resp = Invoke-Qwen
	$todas += "`n`n===== Intento $n =====`n$resp"
	Write-Utf8 (Join-Path $qwenDir "respuestas\$nombre.md") $todas
	[void]$mensajes.Add(@{ role = 'assistant'; content = $resp })

	$contenido = Get-Bloque $resp
	if ($null -eq $contenido) {
		$err = 'La respuesta no tiene ningún bloque de código.'
	} else {
		Write-Utf8 $destino ($contenido + "`n")
		Write-Host "Escrito: $destinoRel" -ForegroundColor Green
		$err = Test-Contenido $contenido
	}

	if ($null -eq $err) { $reporte.ok = $true; break }
	Write-Host "Falló la verificación ($verificar):`n$err" -ForegroundColor Yellow
	$reporte.errores += "intento ${n}: $err"
	if ($n -lt $MaxIntentos) {
		[void]$mensajes.Add(@{ role = 'user'; content = "El archivo tiene este error:`n$err`n`nCorrígelo y responde con el archivo COMPLETO otra vez, en un único bloque de código, sin explicaciones." })
	}
}

if (-not $reporte.ok) {
	if ($existia) { Copy-Item $bak $destino -Force; Write-Host "Restaurado el original (.bak)." -ForegroundColor Yellow }
	elseif (Test-Path $destino) { Remove-Item $destino -Force; Write-Host "Borrado el destino fallido (no existía antes)." -ForegroundColor Yellow }
}
if ($existia -and $reporte.ok) { Write-Host "Copia del original: $destinoRel.bak" }

$reporte.segundos = [math]::Round($sw.Elapsed.TotalSeconds, 1)
Write-Utf8 (Join-Path $qwenDir "reportes\$nombre.json") (($reporte | ConvertTo-Json -Depth 4))
try { Invoke-RestMethod -Uri "$ollama/api/generate" -Method Post -Body (@{ model = $modeloUsado; keep_alive = 0 } | ConvertTo-Json) -ContentType 'application/json' -TimeoutSec 10 | Out-Null } catch {}

if ($reporte.ok) { Write-Host ("OK en {0} intento(s), {1} s. Revisa el diff antes de darla por hecha." -f $reporte.intentos, $reporte.segundos) -ForegroundColor Green; exit 0 }
Write-Host "FALLO tras $($reporte.intentos) intento(s). Ver _scripts/qwen/reportes/$nombre.json y respuestas/$nombre.md" -ForegroundColor Red
exit 1
