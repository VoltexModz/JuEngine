[CmdletBinding()]
param(
    [string]$Destination,
    [string]$LocalPackages,
    [string]$RuntimeVersion
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if (!$Destination) {$Destination=Join-Path $root 'artifacts/JuEngine-win-x64'}
if (Test-Path -LiteralPath $Destination) {throw 'Choose a new empty destination path.'}
$folder=(New-Item -ItemType Directory -Path $Destination -Force).FullName
$options=@('-p:PublishSingleFile=true','-p:IncludeNativeLibrariesForSelfExtract=true','-p:DebugType=None','-p:Deterministic=true')
if ($LocalPackages) {$options+=@("-p:RestoreSources=$LocalPackages",'-p:NuGetAudit=false')}
if ($RuntimeVersion) {$options+="-p:RuntimeFrameworkVersion=$RuntimeVersion"}
dotnet publish "$root/src/JuLab.Game/JuLab.Game.csproj" --nologo -c Release -v quiet -r win-x64 --self-contained true @options -o "$folder"
if($LASTEXITCODE){throw 'Publish failed'}
$assets=Join-Path $folder 'assets/modern'
if(!(Test-Path -LiteralPath "$assets/inventory.sha256")){throw 'Missing assets'}
$expected=@('inventory.sha256')
foreach($line in Get-Content -LiteralPath "$assets/inventory.sha256"){
    if($line -cnotmatch '^([a-f0-9]{64})  ((?:sprites|campaigns|audio)/[a-z0-9_-]+\.(?:png|wav|lvl2)|manifest\.json)$'){throw 'Invalid inventory'}
    $file=$Matches[2];$hash=$Matches[1]
    if((Get-FileHash -LiteralPath (Join-Path $assets $file)).Hash -ne $hash){throw $file}
    $expected+=$file
}
$actual=@(Get-ChildItem -LiteralPath $assets -File -Recurse -Force | ForEach-Object {$_.FullName.Substring($assets.Length+1).Replace('\','/')})
if(Compare-Object $actual $expected){throw 'Unexpected modern asset'}
if(@(Get-ChildItem -LiteralPath $folder -Recurse -File -Force).Count -ne $expected.Count+1){throw 'Unexpected release payload'}
if(!(Test-Path -LiteralPath (Join-Path $folder 'JuLab.exe'))){throw 'Missing application'}
$null=New-Item -ItemType Directory -Path "$folder/assets/original"
foreach($doc in @('START.md','QUICKSTART.en.md','THIRD_PARTY.md','LICENSE')){
    Copy-Item -LiteralPath (Join-Path $root $doc) -Destination $folder
}
$runtime=(Get-Content -LiteralPath "$root/src/JuLab.Game/obj/project.assets.json" -Raw | ConvertFrom-Json)
$licenseFolder=(New-Item -ItemType Directory -Path (Join-Path $folder 'licenses')).FullName
foreach($package in @('microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64')){
    $entry=$runtime.project.frameworks.PSObject.Properties.Value.downloadDependencies | Where-Object {$_.name -ieq $package} | Select-Object -First 1
    $version=if($RuntimeVersion){$RuntimeVersion}elseif($entry){($entry.version -replace '^\[','').Split(',')[0].TrimEnd(']')}else{$null}
    if(!$version){throw "Missing runtime version for $package"}
    foreach($base in $runtime.packageFolders.PSObject.Properties.Name) {
        $path=Join-Path $base "$package/$version"
        if(Test-Path -LiteralPath $path) {
            foreach($notice in Get-ChildItem -LiteralPath $path -File | Where-Object {$_.Name -match '^(LICENSE|THIRD-PARTY-NOTICES)(\.txt)?$'}){
                Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $licenseFolder "$package-$($notice.Name)")
            }
        }
    }
}
if(@(Get-ChildItem -LiteralPath $licenseFolder -File).Count -lt 3){throw 'Missing runtime notices'}
Write-Output "Windows package verified: $folder"
