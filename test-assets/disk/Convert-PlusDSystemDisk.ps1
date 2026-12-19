param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Destination
)

$ErrorActionPreference = 'Stop'
$sourcePath = (Resolve-Path -LiteralPath $Source).Path
$destinationPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
$inputBytes = [IO.File]::ReadAllBytes($sourcePath)
$signature = "MV - CPCEMU Disk-File`r`nDisk-Info`r`n"
if ($inputBytes.Length -lt 256 -or
    [Text.Encoding]::ASCII.GetString($inputBytes, 0, $signature.Length) -cne $signature -or
    $inputBytes[48] -ne 80 -or $inputBytes[49] -ne 2) {
    throw 'Expected a standard 80-track, double-sided DSK.'
}

$trackSize = [int]$inputBytes[50] + 256 * $inputBytes[51]
if ($trackSize -lt 256 + 10 * 512 -or $inputBytes.Length -ne 256 + 160 * $trackSize) {
    throw 'Invalid DSK track size.'
}

$outputBytes = [byte[]]::new(819200)
for ($slot = 0; $slot -lt 160; $slot++) {
    $track = 256 + $slot * $trackSize
    if ([Text.Encoding]::ASCII.GetString($inputBytes, $track, 12) -cne "Track-Info`r`n" -or
        $inputBytes[$track + 16] -ne [math]::Floor($slot / 2) -or
        $inputBytes[$track + 17] -ne $slot % 2 -or
        $inputBytes[$track + 20] -ne 2 -or $inputBytes[$track + 21] -ne 10) {
        throw "Unexpected geometry in DSK track slot $slot."
    }
    $seen = [System.Collections.Generic.HashSet[int]]::new()
    for ($sector = 0; $sector -lt 10; $sector++) {
        $id = $inputBytes[$track + 24 + $sector * 8 + 2]
        if ($id -lt 1 -or $id -gt 10 -or !$seen.Add($id)) {
            throw "Unexpected or duplicate sector ID $id in track slot $slot."
        }
        [Array]::Copy($inputBytes, $track + 256 + $sector * 512, $outputBytes, ($slot * 10 + $id - 1) * 512, 512)
    }
}

# Preserve the source and never overwrite an existing disk.
$stream = [IO.File]::Open($destinationPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
try {
    $stream.Write($outputBytes, 0, $outputBytes.Length)
}
finally {
    $stream.Dispose()
}
