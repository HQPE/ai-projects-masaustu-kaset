<#
    Kaset: çalan şarkıyı dönen bir piksel kasette gösterir (ai-projects-masaustu-kaset)
    Kurulum gerektirmez. Başlatmak için Kaset.vbs dosyasına çift tıkla; kapatmak için sağ alttaki simgeden "Çıkış".
#>
param([switch]$Yukle)   # -Yukle: yalnızca derler, pencereyi açmaz (denemeler için)
$ErrorActionPreference = 'Stop'
$Here = Split-Path -Parent $MyInvocation.MyCommand.Path
try {
    $src = [IO.File]::ReadAllText((Join-Path $Here 'Kaset.cs'), [Text.Encoding]::UTF8)
    # Windows'un medya bilgisini okuyan parcalar da eklenerek derlenir
    $meta = Join-Path $env:WINDIR 'System32\WinMetadata'; $net = [Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()
    $opt = New-Object System.CodeDom.Compiler.CompilerParameters; $opt.GenerateInMemory = $true
    foreach ($r in 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', "$net\System.Runtime.dll", "$net\System.Runtime.InteropServices.WindowsRuntime.dll", "$net\System.Runtime.WindowsRuntime.dll", "$meta\Windows.Foundation.winmd", "$meta\Windows.Media.winmd") { [void]$opt.ReferencedAssemblies.Add($r) }
    $out = (New-Object Microsoft.CSharp.CSharpCodeProvider).CompileAssemblyFromSource($opt, $src)
    if ($out.Errors.HasErrors) { throw (($out.Errors | ForEach-Object { $_.ToString() }) -join [Environment]::NewLine) }
    $app = $out.CompiledAssembly.GetType('KasetApp.App')
    if ($Yukle) { return $app }
    [void]$app.GetMethod('Run').Invoke($null, @($MyInvocation.MyCommand.Path))
} catch {
    if ($Yukle) { throw }
    Add-Content -LiteralPath (Join-Path $Here 'kaset-hata.log') -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  ' + ($_ | Out-String)) -Encoding UTF8
}