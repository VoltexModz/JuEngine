[CmdletBinding()]
param([string]$OriginalDirectory = $env:JU_ORIGINAL_DIR)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$hashes = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$names = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$sha = [Security.Cryptography.SHA256]::Create()
function Get-BlobHash([byte[]]$Data) {
    return [BitConverter]::ToString($sha.ComputeHash($Data)).Replace('-','').ToLowerInvariant()
}
function Read-IndexBlob([string]$Id) {
    if ($Id -notmatch '^[a-f0-9]{40,64}$') {throw 'Invalid git object'}
    $size = & git cat-file -s $Id
    if ($LASTEXITCODE -or [long]$size -gt 67108864) { throw 'Invalid or large Git object' }
    $start = [Diagnostics.ProcessStartInfo]::new('git',"cat-file blob $Id")
    $start.WorkingDirectory = (Get-Location).Path
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $proc = [Diagnostics.Process]::Start($start)
    $stream = [IO.MemoryStream]::new()
    try {
        $proc.StandardOutput.BaseStream.CopyTo($stream)
        $proc.WaitForExit()
        if ($proc.ExitCode -or $stream.Length -ne [long]$size) {throw 'Git read failed'}
        return ,$stream.ToArray()
    } finally { $stream.Dispose(); $proc.Dispose() }
}
function Add-PrivateInventory([string]$Folder) {
    if (!(Test-Path -LiteralPath $Folder -PathType Container)) {throw 'Missing private directory'}
    foreach ($f in Get-ChildItem -LiteralPath $Folder -File -Recurse) {
        [void]$hashes.Add((Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash)
        [void]$names.Add($f.Name)
        if ($f.Extension -ne '.stg') {continue}
        if ($f.Length -gt 134217728) { throw 'Archive too large' }
        $b=[IO.File]::ReadAllBytes($f.FullName)
        if ($b.Length -lt 15940 -or [Text.Encoding]::ASCII.GetString($b,0,4) -cne 'stg2') {throw 'Unknown archive'}
        $count=[BitConverter]::ToInt32($b,22)
        if ($count -ne 350) { throw 'Unknown directory format' }
        for ($i=0; $i -lt $count; $i++){
            $r=540+44*$i
            $len=[BitConverter]::ToUInt16($b,$r)
            $n=[BitConverter]::ToInt32($b,($r+7))
            $o=[BitConverter]::ToInt32($b,($r+11))
            if ($len -lt 1 -or $len -gt 29 -or $o -lt 15940 -or $n -le 0 -or ([long]$o+$n) -gt $b.Length) {throw 'Archive range'}
            [void]$names.Add([Text.Encoding]::ASCII.GetString($b,($r+15),$len))
            [void]$hashes.Add([BitConverter]::ToString($sha.ComputeHash($b,$o,$n)).Replace('-',''))
        }
    }
}
if ($OriginalDirectory) {Add-PrivateInventory $OriginalDirectory}
$repo = & git rev-parse --show-toplevel
if ($LASTEXITCODE -ne 0) {throw 'Run in a Git working tree'}
Push-Location -LiteralPath $repo
try {
    $items = @(& git -c core.quotepath=false ls-files --stage)
    if ($LASTEXITCODE -or !$items.Count) {throw 'Empty index'}
    $blobs = @{}
    foreach ($line in $items) {
        if ($line -notmatch '^100(?:644|755) ([0-9a-f]{40,64}) 0\t([a-zA-Z0-9_.\-/]+)$') {throw 'Non-regular or ambiguous index path'}
        $path=$Matches[2];$object=$Matches[1]
        $leaf=[IO.Path]::GetFileName($path)
        if ($path -match '(^|/)(assets/original|rea|abgleich-[^/]*|messung|bin|obj|[^/]*\.rep|decomp[^/]*|exports|dumps?)(/|$)' -or
            $path -match '(beetle.?ju|ghidra|spritecell|spriteplayer|sprit[e]?monster|start[0-9]{2}|\.stg|\.dmo|\.sav|\.dll|\.exe|\.pak|\.dat|\.gpr|\.raw|\.dmp|\.bin|\.zip|\.pdb|tabellen\.json)' -or $names.Contains($leaf)) {throw "Blocked path: $path"}
        if ($path -cnotmatch '^(?:\.github/workflows/ci\.yml|\.gitignore|\.gitattributes|LICENSE|(?:README|START|QUICKSTART\.en|THIRD_PARTY)\.md|JuEngine\.sln|tools/(?:build_release\.ps1|generate_modern_assets\.py|verify_clean_repo\.ps1|requirements\.txt|start_local\.ps1)|(?:AssetKit|AssetTests|Studio|src/JuLab\.Game|src/JuEngine\.Core)/[A-Za-z0-9_.]+\.(?:cs|csproj)|assets/modern/(?:manifest\.json|inventory\.sha256|sprites/[a-z0-9_-]+\.png|audio/[a-z0-9_-]+\.wav|campaigns/modern0[123]\.lvl2))$') {throw "Outside public package: $path"}
        if ($blobs.ContainsKey($path)) {throw 'Case collision'}
        $data=Read-IndexBlob $object
        $digest=Get-BlobHash $data
        if ($hashes.Contains($digest)) {throw "Private content: $path"}
        if ($path -match '\.(png|wav|lvl2)$'){
            if ($data.Length -lt 16) {throw "Truncated file: $path"}
            $magic=[BitConverter]::ToString($data,0,4)
            $expected=@{'.png'='89-50-4E-47';'.wav'='52-49-46-46';'.lvl2'='4C-56-4C-32'}
            if ($magic -ne $expected[[IO.Path]::GetExtension($path)]) {throw "Wrong magic: $path"}
        } else {
            $text=[Text.UTF8Encoding]::new($false,$true).GetString($data)
            if ($text.Contains([char]0) -or $text -match '(?im)^(MZ|version https://git-lfs|[0-9a-f]{8}:\s+[0-9a-f]{2} )|[a-z0-9+/]{1200}|(?:0x[0-9a-f]{2},\s*){100}') {throw "Binary or dump: $path"}
            foreach($m in [regex]::Matches($text,'(?i)[a-f0-9]{64}')){
                if($hashes.Contains($m.Value)){throw "Private hash: $path"}
            }
            if ($path -eq 'assets/modern/inventory.sha256') {$inventory=$text}
        }
        $blobs[$path]=$digest
    }
    $checked=0
    $seen=[Collections.Generic.HashSet[string]]::new()
    foreach ($line in $inventory -split '\r?\n') {
        if (!$line) {continue}
        if ($line -cnotmatch '^([a-f0-9]{64})  (.+)$') {throw 'Invalid inventory'}
        $asset='assets/modern/'+$Matches[2]
        if (!$seen.Add($asset) -or $blobs[$asset] -ne $Matches[1]) {throw "Inventory mismatch: $asset"}
        $checked++
    }
    if ($checked -ne @($blobs.Keys | Where-Object { $_ -like 'assets/modern/*' -and $_ -notlike '*.sha256' }).Count) {throw 'Unknown asset'}
    Write-Output "OK: $($items.Count) indexed files, $checked inventory entries, $($hashes.Count) local private hashes checked."
} finally {Pop-Location; $sha.Dispose()}