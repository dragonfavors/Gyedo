CONFIG = ENV['CONFIG'] || 'Debug'

CORE_CSPROJ = 'Source/Gyedo.Core/Gyedo.Core.csproj'
CSPROJ = 'Source/Gyedo.Wpf/Gyedo.Wpf.csproj'
AVALONIA_CSPROJ = 'Source/Gyedo.Avalonia/Gyedo.Avalonia.csproj'
TEMPLATES_CSPROJ = 'Source/Gyedo.Templates/Gyedo.Templates.csproj'

TEMPLATES_DIR = 'Source/Gyedo.Templates/templates'

desc "Build the project using the current CONFIG (or Debug)"
task :build do
  sh 'dotnet', 'build', '-c', CONFIG, 'Gyedo.sln'
end

desc "Run unit tests using the current CONFIG (or Debug)"
task :test do
  sh 'dotnet', 'test', '-c', CONFIG, 'Gyedo.sln'
end

desc "Create NuGet package"
task :package do
  sh 'dotnet', 'pack', '--no-build', '-c', CONFIG, CORE_CSPROJ, '-p:IncludeSymbols=true'
  sh 'dotnet', 'pack', '--no-build', '-c', CONFIG, CSPROJ, '-p:IncludeSymbols=true'
  sh 'dotnet', 'pack', '--no-build', '-c', CONFIG, AVALONIA_CSPROJ, '-p:IncludeSymbols=true'
  sh 'dotnet', 'pack', '-c', CONFIG, TEMPLATES_CSPROJ
end

desc "Bump version number"
task :version, [:version] do |t, args|
  parts = args[:version].split('.')
  parts << '0' if parts.length == 3
  version = parts.join('.')

  [CORE_CSPROJ, CSPROJ, AVALONIA_CSPROJ, TEMPLATES_CSPROJ].each do |csproj|
    content = IO.read(csproj)
    content[/<VersionPrefix>(.+?)<\/VersionPrefix>/, 1] = version
    File.open(csproj, 'w'){ |f| f.write(content) }
  end

  Dir[File.join(TEMPLATES_DIR, '**/*.csproj')].each do |csproj|
    content = IO.read(csproj)
    content[/<PackageReference Include="Gyedo\.(?:Wpf|Avalonia)" Version="(.+?)" \/>/, 1] = version
    File.open(csproj, 'w'){ |f| f.write(content) }
  end
end
