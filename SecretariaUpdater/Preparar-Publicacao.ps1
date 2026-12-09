[CmdletBinding()]
param(
    [string] $PastaPublicacao = '\\10.32.157.22\Gerenciador\Atualizacoes\Secretaria',
    [string] $CaminhoCertificado,
    [switch] $SomenteCompilar,
    [ValidatePattern('^[0-9a-fA-F]{40}$')]
    [string] $ImpressaoDigitalCertificado = '1C233D6B97F2DAEF08E4867B5903B154638903DD'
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

function Get-CertificadoPublicacao([string] $caminhoPublico, [string] $impressaoDigital) {
    if ($caminhoPublico) {
        if (!(Test-Path -LiteralPath $caminhoPublico -PathType Leaf)) {
            throw "Certificado público não encontrado em: $caminhoPublico"
        }
        $arquivoPublico = (Get-Item -LiteralPath $caminhoPublico).FullName
        $certificadoPublico = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($arquivoPublico)
        try {
            $impressaoDigital = $certificadoPublico.Thumbprint
        } finally {
            $certificadoPublico.Dispose()
        }
    }

    $certificado = Get-Item -LiteralPath ('Cert:\CurrentUser\My\' + $impressaoDigital) -ErrorAction SilentlyContinue
    if ($null -eq $certificado -or !$certificado.HasPrivateKey) {
        throw 'O certificado de publicação com a chave privada não foi encontrado na conta atual do Windows.'
    }
    return $certificado
}

function Get-VerificadorSenha([Security.SecureString] $senha, [byte[]] $sal) {
    $bytes = [byte[]]::new($senha.Length * 2)
    $ponteiro = [Runtime.InteropServices.Marshal]::SecureStringToGlobalAllocUnicode($senha)
    try {
        [Runtime.InteropServices.Marshal]::Copy($ponteiro, $bytes, 0, $bytes.Length)
        $derivador = [Security.Cryptography.Rfc2898DeriveBytes]::new(
            $bytes, $sal, 600000, [Security.Cryptography.HashAlgorithmName]::SHA256)
        try {
            return [Convert]::ToBase64String($derivador.GetBytes(32))
        } finally {
            $derivador.Dispose()
        }
    } finally {
        [Array]::Clear($bytes, 0, $bytes.Length)
        [Runtime.InteropServices.Marshal]::ZeroFreeGlobalAllocUnicode($ponteiro)
    }
}

function Confirmar-PublicacaoPorSenha([string] $arquivoSenha, [version] $versao) {
    $jaCadastrada = Test-Path -LiteralPath $arquivoSenha -PathType Leaf
    $prompt = if ($jaCadastrada) {
        "Digite a senha para publicar a versão $versao. Enter cancela"
    } else {
        "Crie sua senha de publicação para esta conta do Windows. Enter cancela"
    }
    $senha = Read-Host -Prompt $prompt -AsSecureString
    try {
        if ($null -eq $senha -or $senha.Length -eq 0) { return $false }

        if ($jaCadastrada) {
            $registro = Get-Content -LiteralPath $arquivoSenha -Raw | ConvertFrom-Json
            $sal = [Convert]::FromBase64String($registro.sal)
            if ([Convert]::FromBase64String($registro.verificador).Length -ne 32 -or $sal.Length -ne 16) {
                throw 'O registro local da senha de publicação é inválido.'
            }

            if ((Get-VerificadorSenha $senha $sal) -ceq $registro.verificador) { return $true }
            Write-Host 'Senha de publicação incorreta.'
            return $false
        }

        $repetida = Read-Host -Prompt "Repita a senha para cadastrá-la e publicar a versão $versao. Enter cancela" -AsSecureString
        try {
            if ($null -eq $repetida -or $repetida.Length -eq 0) { return $false }
            $sal = [byte[]]::new(16)
            $sorteador = [Security.Cryptography.RandomNumberGenerator]::Create()
            try { $sorteador.GetBytes($sal) } finally { $sorteador.Dispose() }

            $verificador = Get-VerificadorSenha $senha $sal
            if ((Get-VerificadorSenha $repetida $sal) -cne $verificador) {
                Write-Host 'As senhas digitadas são diferentes.'
                return $false
            }

            $registro = @{ sal = [Convert]::ToBase64String($sal); verificador = $verificador } | ConvertTo-Json
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($arquivoSenha))
            $arquivo = [IO.File]::Open($arquivoSenha, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
            try {
                $dados = [Text.Encoding]::UTF8.GetBytes($registro)
                $arquivo.Write($dados, 0, $dados.Length)
            } finally {
                $arquivo.Dispose()
            }
            return $true
        } finally {
            if ($null -ne $repetida) { $repetida.Dispose() }
        }
    } finally {
        if ($null -ne $senha) { $senha.Dispose() }
    }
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
    $certificado = Get-CertificadoPublicacao $CaminhoCertificado $ImpressaoDigitalCertificado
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
$arquivoSenha = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Secretaria\Publicacao\senha.json'
if (!(Confirmar-PublicacaoPorSenha $arquivoSenha $versao)) {
    Write-Host 'Publicação cancelada. O executável preparado está disponível para teste.'
    return
}

& (Join-Path $PSScriptRoot 'Publicar-Secretaria.ps1') -Executavel $executavel -PastaPublicacao $pastaPublicacaoReal -Certificado $certificado -HashEsperado $hashTestado
