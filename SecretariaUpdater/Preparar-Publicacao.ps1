[CmdletBinding()]
param(
    [string] $PastaPublicacao = '\\10.32.157.22\Gerenciador\Atualizacoes\Secretaria',
    [string] $CaminhoCertificado = (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'OCI App\SecretariaAtualizacao.cer'),
    [switch] $SomenteCompilar
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$projeto = Join-Path $raiz 'Project\Projeto.vbproj'
$assembly = Join-Path $raiz 'Project\My Project\AssemblyInfo.vb'
$executavel = Join-Path $raiz 'Project\bin\Debug\Secretaria.exe'
$pastaPublicacaoReal = (Get-Item -LiteralPath $PastaPublicacao).FullName

function Get-VersaoParaPublicar([version] $versaoLocal, [version] $maiorVersaoNoServidor) {
    if ($versaoLocal -gt $maiorVersaoNoServidor) {
        return $versaoLocal
    }
    if ($maiorVersaoNoServidor.Revision -ge 65534) {
        throw 'Atualize a versão principal, secundária ou de compilação em AssemblyInfo.vb.'
    }
    return [version]::new($maiorVersaoNoServidor.Major, $maiorVersaoNoServidor.Minor,
        $maiorVersaoNoServidor.Build, ($maiorVersaoNoServidor.Revision + 1))
}

$vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere -PathType Leaf)) {
    throw 'O instalador do Visual Studio não foi encontrado.'
}
$caminhosMsbuild = @(& $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\MSBuild.exe')
if ($LASTEXITCODE -ne 0) {
    throw 'A consulta à instalação do Visual Studio falhou.'
}
$msbuild = $caminhosMsbuild | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
if (!$msbuild) {
    throw 'O MSBuild não foi encontrado na instalação do Visual Studio.'
}
if (Get-Process Secretaria -ErrorAction SilentlyContinue | Where-Object Path -eq $executavel) {
    throw 'Feche o Secretaria da pasta Project\bin\Debug e rode o comando novamente.'
}

$maiorVersaoNoServidor = [version]'0.0.0.0'
$manifesto = Join-Path $pastaPublicacaoReal 'versao.json'
if (Test-Path -LiteralPath $manifesto -PathType Leaf) {
    $maiorVersaoNoServidor = [version]((Get-Content -LiteralPath $manifesto -Raw | ConvertFrom-Json).versao)
    if ($null -eq $maiorVersaoNoServidor -or $maiorVersaoNoServidor.Revision -lt 0) {
        throw 'O versao.json precisa anunciar uma versão com quatro números.'
    }
}
# Um executável pode ter sido copiado em uma publicação interrompida.
foreach ($pacote in Get-ChildItem -LiteralPath $pastaPublicacaoReal -Filter 'Secretaria-*.exe' -File) {
    if ($pacote.Name -match '^Secretaria-(\d+\.\d+\.\d+\.\d+)\.exe$') {
        $versaoExistente = [version]$Matches[1]
        if ($versaoExistente -gt $maiorVersaoNoServidor) {
            $maiorVersaoNoServidor = $versaoExistente
        }
    }
}

if (!$SomenteCompilar) {
    $certificadoPublico = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($CaminhoCertificado)
    try {
        $certificado = Get-Item -LiteralPath ('Cert:\CurrentUser\My\' + $certificadoPublico.Thumbprint)
        if (!$certificado.HasPrivateKey) {
            throw 'A chave privada do certificado de publicação precisa estar nesta conta do Windows.'
        }
    } finally {
        $certificadoPublico.Dispose()
    }
}

$leitor = [IO.StreamReader]::new($assembly, [Text.UTF8Encoding]::new($false, $true), $true)
try {
    $texto = $leitor.ReadToEnd()
    $codificacao = $leitor.CurrentEncoding
} finally {
    $leitor.Dispose()
}
$declaracoes = [regex]::Matches($texto, '(?m)^[ \t]*<Assembly:[ \t]*AssemblyFileVersion[ \t]*\([ \t]*"(?<versao>\d+\.\d+\.\d+\.\d+)"[ \t]*\)[ \t]*>')
if ($declaracoes.Count -ne 1) {
    throw 'Era esperada uma única AssemblyFileVersion com quatro números em AssemblyInfo.vb.'
}
$campoVersao = $declaracoes[0].Groups['versao']
$versaoLocal = [version]$campoVersao.Value
$versao = Get-VersaoParaPublicar $versaoLocal $maiorVersaoNoServidor
if ($versao -ne $versaoLocal) {
    $texto = $texto.Remove($campoVersao.Index, $campoVersao.Length).Insert($campoVersao.Index, $versao.ToString())
    [IO.File]::WriteAllText($assembly, $texto, $codificacao)
}

Write-Host "Compilando o Secretaria $versao em Release / Any CPU..."
& $msbuild $projeto /t:Build /p:Configuration=Release /p:Platform=AnyCPU /m /v:minimal
if ($LASTEXITCODE -ne 0) {
    throw 'A compilação falhou. Corrija os erros e execute o comando novamente.'
}
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($executavel)
$versaoCompilada = [version]::new($info.FileMajorPart, $info.FileMinorPart, $info.FileBuildPart, $info.FilePrivatePart)
if ($versaoCompilada -ne $versao) {
    throw "A compilação gerou a versão $versaoCompilada. Era esperada a versão $versao."
}
Write-Host "Versão $versao pronta para teste em $executavel."
if ($SomenteCompilar) { return }

$hashTestado = (Get-FileHash -LiteralPath $executavel -Algorithm SHA256).Hash
Start-Process -FilePath $executavel -ArgumentList '--apos-atualizacao' -WorkingDirectory (Split-Path $executavel -Parent)
Write-Host "Teste o ajuste na janela do Secretaria e confira o título v$versao."
$resposta = Read-Host "Para publicar no servidor, digite $versao. Pressione Enter para encerrar"
if ($resposta.Trim() -cne $versao.ToString()) {
    Write-Host 'Publicação cancelada. O executável preparado está disponível para teste.'
    return
}

& (Join-Path $PSScriptRoot 'Publicar-Secretaria.ps1') -Executavel $executavel -PastaPublicacao $pastaPublicacaoReal -Certificado $certificado -HashEsperado $hashTestado
