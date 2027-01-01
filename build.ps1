#Requires -Version 7.0
# Only Restore uses NuGet.org. Tests never run the release program.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Restore','Core','Hand','Test','Publish','Release')][string]$Task,
    [Parameter(Mandatory)][string]$Output,
    [string]$DotNet=(Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source,
    [string]$Assets=(Join-Path $PSScriptRoot 'assets'),
    [string]$Packages=(Join-Path $PSScriptRoot '.packages')
)
$ErrorActionPreference='Stop'
if(!$IsWindows){throw 'The build requires Windows x64.'}
$cli=(Resolve-Path -LiteralPath $DotNet).Path
if(!(Test-Path -LiteralPath $Packages -PathType Container)){
    if($Task -eq 'Restore'){[void](New-Item -Path $Packages -ItemType Directory -Force)}
    elseif($Task -ne 'Core'){throw 'Package cache not found. Run -Task Restore first.'}
}
if(Test-Path -LiteralPath $Output){ throw 'Use a new output directory for each build.' }
$root=(New-Item -Path $Output -ItemType Directory).FullName
# Logs and test images belong to this machine, even if Output is inside the repo.
'*' | Set-Content -LiteralPath "$root/.gitignore" -Encoding ascii
$logs=(New-Item -Path "$root/log" -ItemType Directory).FullName
$offline=(New-Item -Path "$root/empty" -ItemType Directory).FullName
$toolHome=(New-Item -Path "$root/cli" -ItemType Directory).FullName
$environment=@{
    DOTNET_ROOT=(Split-Path -Parent $cli)
    DOTNET_CLI_HOME=$toolHome
    DOTNET_CLI_TELEMETRY_OPTOUT='1'
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
    DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
    DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
    DOTNET_MULTILEVEL_LOOKUP='0'
    DOTNET_NOLOGO='1'
}
if(Test-Path -LiteralPath $Packages -PathType Container){
    $environment.NUGET_PACKAGES=(Resolve-Path -LiteralPath $Packages).Path
}
$previous=@{}
Push-Location -LiteralPath $PSScriptRoot
try {
    foreach($entry in $environment.GetEnumerator()){
        $previous[$entry.Key]=[Environment]::GetEnvironmentVariable($entry.Key)
        [Environment]::SetEnvironmentVariable($entry.Key,$entry.Value)
    }
    $sdk=& $cli --version
    if($LASTEXITCODE -ne 0){throw 'Install the x64 .NET SDK specified in global.json.'}
    # Do not inherit the user's feeds, source mappings or fallback package folders.
    $config=Join-Path $root 'NuGet.Config'
    '<configuration><packageSources><clear /></packageSources></configuration>' |
        Set-Content -LiteralPath $config -Encoding utf8NoBOM
    if($Task -eq 'Restore'){
        foreach($project in 'src/DoroCursor.csproj','tests/DoroCursor.Tests.csproj'){
            & $cli restore $project --artifacts-path "$root/build" --configfile $config --no-http-cache `
                --source 'https://api.nuget.org/v3/index.json' -p:Configuration=Release -p:WithAssets=true |
                Tee-Object -FilePath "$logs/restore.txt" -Append
            if($LASTEXITCODE -ne 0){throw "Restore failed for $project."}
        }
        return
    }
    $options=@('-c','Release','--artifacts-path',"$root/build","-p:RestoreSources=$offline",'-p:UseSharedCompilation=false')
    $options+="-p:RestoreConfigFile=$config"
    if($Task -ne 'Core'){
        $assetsDir=(Resolve-Path -LiteralPath $Assets).Path
        $files='doro.bin','orange.bin','finger.bin','Orange.ico','Gallery.png'
        if($Task -in 'Publish','Release'){ $files+='ThirdPartyNotices.txt' }
        $resources=foreach($name in $files){
            $file=Join-Path $assetsDir $name
            if(!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -eq 0){throw "Missing $name"}
            "$name=$((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash)"
        }
        $resources | Set-Content -LiteralPath "$logs/resources.txt" -Encoding ascii
        $options+="-p:AssetsPath=$assetsDir"
    }
    if($Task -in 'Publish','Release'){
        & $cli publish 'src/DoroCursor.csproj' @options -o "$root/release" | Tee-Object -FilePath "$logs/publish.txt"
        if($LASTEXITCODE -ne 0){throw 'Publish failed.'}
        $exe=Get-Item -LiteralPath "$root/release/DoroCursor.exe"
        if(@(Get-ChildItem -LiteralPath "$root/release" -Force).Count -ne 1){throw 'Unexpected release files.'}
        $info=$exe.VersionInfo
        $manifest=[xml](Get-Content -Raw -Encoding UTF8 -LiteralPath 'src/DoroCursor.csproj')
        $versions=$manifest.SelectSingleNode('/Project/PropertyGroup[@Label="DesktopRelease"]')
        if($null -eq $versions -or $info.FileVersion -ne $versions.FileVersion -or
            $info.ProductVersion -ne $versions.Version){throw 'Version mismatch.'}
        $identity=@(
            "sdk=$sdk"
            "version=$($info.ProductVersion)"
            "fileVersion=$($info.FileVersion)"
            "bytes=$($exe.Length)"
            "sha256=$((Get-FileHash -LiteralPath $exe.FullName).Hash)"
        )
        $identity | Set-Content -LiteralPath "$logs/build.txt" -Encoding ascii
        $identity
    } else {
        if($Task -in 'Test','Hand'){$options+='-p:WithAssets=true'}
        & $cli build 'tests/DoroCursor.Tests.csproj' @options -o "$root/runner" | Tee-Object -FilePath "$logs/build.txt"
        if($LASTEXITCODE -ne 0){throw 'Test build failed.'}
        if($Task -in 'Test','Hand'){
            $modes=if($Task -eq 'Hand'){'hand'}else{'chrome','instance','hand','formal'}
            foreach($mode in $modes){
                & $cli "$root/runner/DoroCursor.Tests.dll" "--$mode" | Tee-Object -FilePath "$logs/$mode.txt"
                if($LASTEXITCODE -ne 0){throw "$mode checks failed."}
            }
        }
        if($Task -eq 'Hand'){
            $replay=Get-Item -Path "$root/runner/checks/*/hand/replay.html" -ErrorAction Stop
            if(!$replay){throw 'Missing replay'}
            Write-Output $replay.FullName
            return
        }
        & $cli "$root/runner/DoroCursor.Tests.dll" | Tee-Object -FilePath "$logs/tests.txt"
        if($LASTEXITCODE -ne 0){throw 'Checks failed.'}
    }
} finally {
    foreach($entry in $previous.GetEnumerator()){[Environment]::SetEnvironmentVariable($entry.Key,$entry.Value)}
    Pop-Location
}
