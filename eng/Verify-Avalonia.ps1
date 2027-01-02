# 샘플은 소스로, 생성 앱은 임시 NuGet 피드로 빌드합니다.
param(
    [Parameter(Mandatory)]
    [ValidateSet('Desktop', 'Android', 'iOS', 'Browser')]
    [string] $Platform,
    [string] $Output = (Join-Path ([IO.Path]::GetTempPath()) "gyedo-$([guid]::NewGuid())")
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repo = Split-Path $PSScriptRoot
$version = '0.0.0-check.' + [DateTime]::UtcNow.Ticks
$outputDir = [IO.Path]::GetFullPath($Output)
$feed = Join-Path $outputDir 'packages'
$demo = Join-Path $outputDir 'GyedoSmoke'
$hive = Join-Path $outputDir 'hive'
if (Test-Path $demo) { throw "이미 앱이 있는 경로입니다. $demo" }

Push-Location $repo
try {
    foreach ($id in 'Gyedo.Core', 'Gyedo.Avalonia', 'Gyedo.Templates') {
        dotnet pack "Source/$id/$id.csproj" -c Release "-p:Version=$version" -o $feed
    }

    @'
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Gyedo.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
'@ | Set-Content "$outputDir/NuGet.Config" -Encoding utf8
    dotnet new install "$feed/Gyedo.Templates.$version.nupkg" --debug:custom-hive $hive
    dotnet new gyedo-avalonia -n GyedoSmoke -o $demo --no-update-check --debug:custom-hive $hive

    foreach ($app in 'Gyedo.Samples.Avalonia', 'GyedoSmoke') {
        $base = if ($app -eq 'GyedoSmoke') { $demo } else { Join-Path $repo 'Samples/Avalonia' }
        $project = Join-Path $base "$app.$Platform/$app.$Platform.csproj"
        switch ($Platform) {
            Desktop { dotnet build $project -c Release }
            Browser { dotnet publish $project -c Release -o "$outputDir/$app-web" }
            Android {
                dotnet build $project -c Debug -r android-x64 -t:SignAndroidPackage -p:EmbedAssembliesIntoApk=true
                $apk = Get-ChildItem "$base/$app.Android/bin/Debug/net11.0-android" -Recurse -Filter '*-Signed.apk' |
                    Select-Object -First 1
                if (!$apk) { throw "$app APK가 생성되지 않았습니다." }
                Copy-Item -LiteralPath $apk.FullName -Destination "$outputDir/$app.apk"
            }
            iOS {
                dotnet build $project -c Release -r iossimulator-arm64
                $bundle = "$base/$app.iOS/bin/Release/net11.0-ios/iossimulator-arm64/$app.iOS.app"
                if (!(Test-Path $bundle)) { throw "시뮬레이터 앱이 없습니다. $bundle" }
                Copy-Item -LiteralPath $bundle -Destination "$outputDir/$app.app" -Recurse
            }
        }
    }

    $assets = Get-Content "$demo/GyedoSmoke/obj/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
    foreach ($id in 'Gyedo.Core', 'Gyedo.Avalonia') {
        if ($assets.libraries["$id/$version"].type -ne 'package') { throw "패키지 참조 오류 $id $version" }
    }
    Write-Output "PASS $Platform $version $outputDir"
}
finally { Pop-Location }
