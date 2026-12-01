[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Executavel,

    [Parameter(Mandatory)]
    [string] $PastaPublicacao,

    [Parameter(Mandatory)]
    [System.Security.Cryptography.X509Certificates.X509Certificate2] $Certificado,

    [string] $HashEsperado
)

$ErrorActionPreference = 'Stop'
$origem = (Get-Item -LiteralPath $Executavel).FullName
$pasta = (Get-Item -LiteralPath $PastaPublicacao).FullName
if ([Reflection.AssemblyName]::GetAssemblyName($origem).Name -cne 'Secretaria') {
    throw 'Informe o executável compilado do Secretaria.'
}

$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($origem)
$versao = [version]::new($info.FileMajorPart, $info.FileMinorPart, $info.FileBuildPart, $info.FilePrivatePart)
$destino = Join-Path $pasta "Secretaria-$versao.exe"
$manifesto = Join-Path $pasta 'versao.json'
$identificador = [guid]::NewGuid().ToString('N')
$temporarioExe = Join-Path $pasta ".$identificador.exe.tmp"
$temporarioJson = Join-Path $pasta ".$identificador.json.tmp"

if ((Test-Path -LiteralPath $manifesto) -and
    ($versao -lt [version]((Get-Content -LiteralPath $manifesto -Raw | ConvertFrom-Json).versao))) {
    throw 'A pasta já anuncia uma versão mais nova.'
}

$chave = [System.Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($Certificado)
if ($null -eq $chave) { throw 'O certificado deve ter uma chave privada RSA.' }

try {
    if ($chave.KeySize -lt 2048) { throw 'Use uma chave RSA de pelo menos 2048 bits.' }

    [IO.File]::Copy($origem, $temporarioExe)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $arquivo = [IO.File]::OpenRead($temporarioExe)
        try { $hash = $sha.ComputeHash($arquivo) } finally { $arquivo.Dispose() }
    } finally {
        $sha.Dispose()
    }
    $hashCopiado = [BitConverter]::ToString($hash).Replace('-', '')
    if ($HashEsperado -and $hashCopiado -ne $HashEsperado) {
        throw 'O executável foi alterado depois do teste. Prepare e teste novamente antes de publicar.'
    }
    $assinatura = $chave.SignHash(
        $hash,
        [System.Security.Cryptography.HashAlgorithmName]::SHA256,
        [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)

    if ([IO.File]::Exists($destino)) {
        $hashPublicado = (Get-FileHash -LiteralPath $destino -Algorithm SHA256).Hash
        if ($hashPublicado -ne $hashCopiado) {
            throw "A versão $versao já existe com outro conteúdo. Aumente a AssemblyFileVersion e recompile."
        }
    } else {
        [IO.File]::Move($temporarioExe, $destino)
    }

    $json = @{ versao = $versao.ToString(); assinatura = [Convert]::ToBase64String($assinatura) } | ConvertTo-Json
    [IO.File]::WriteAllText($temporarioJson, $json)
    if ([IO.File]::Exists($manifesto)) {
        [IO.File]::Replace($temporarioJson, $manifesto, [NullString]::Value)
    } else {
        [IO.File]::Move($temporarioJson, $manifesto)
    }
    Write-Output "Publicada a versão $versao em $pasta."
} finally {
    $chave.Dispose()
    [IO.File]::Delete($temporarioExe)
    [IO.File]::Delete($temporarioJson)
}
