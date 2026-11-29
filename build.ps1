# Requires: .NET 8 SDK and "dotnet tool install --global wix --version 5.0.2"
$ErrorActionPreference = "Stop"
dotnet publish MicMute/MicMute.csproj -c Release -o publish
wix build installer/Package.wxs -arch x64 -b pub=publish -b res=MicMute -o MicMute.msi
Write-Host "Done: MicMute.msi"
