param(
    [string]$Pasta = (Join-Path (Split-Path $PSScriptRoot -Parent) '.artifacts\releases\v1.0.0'),
    [switch]$PermitirSemAssinatura
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$raiz = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$manifestoPath = Join-Path $Pasta 'version.json'
$assinaturaPath = "$manifestoPath.sig"
$bytesManifesto = [IO.File]::ReadAllBytes($manifestoPath)
$manifesto = [IO.File]::ReadAllText($manifestoPath) | ConvertFrom-Json
$versao = [string]$manifesto.versao
if ($versao -notmatch '\A\d+\.\d+\.\d+\z') { throw 'A versão do manifesto não tem o formato MAJOR.MINOR.PATCH.' }
$urlPacoteEsperada = "https://github.com/LouasDev/SistemaBiblioteca/releases/download/v$versao/SUB-Atualizacao-$versao.zip"
if ([string]$manifesto.url -ne $urlPacoteEsperada) { throw 'O manifesto não aponta para o pacote técnico de atualização desta release.' }

$servico = [IO.File]::ReadAllText((Join-Path $raiz 'SUB-SEEMG\Utils\AtualizacaoService.cs'))
$publica = [regex]::Match($servico, '<RSAKeyValue>.*?</RSAKeyValue>').Value
if (!$publica) { throw 'Chave pública confiada não encontrada no aplicativo.' }
if (Test-Path $assinaturaPath) {
    $rsa = [Security.Cryptography.RSA]::Create()
    try {
        $rsa.FromXmlString($publica)
        $sig = [Convert]::FromBase64String([IO.File]::ReadAllText($assinaturaPath).Trim())
        if (!$rsa.VerifyData($bytesManifesto, $sig,
            [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)) {
            throw 'A assinatura do manifesto não confere com a chave pública do aplicativo.'
        }
    } finally { $rsa.Dispose() }
} elseif (!$PermitirSemAssinatura) {
    throw 'version.json.sig não existe. Só use -PermitirSemAssinatura antes de enviar o manifesto ao responsável pela chave.'
}

$zip = Join-Path $Pasta "SUB-Atualizacao-$versao.zip"
$setup = Join-Path $Pasta "SUB-Setup-$versao.exe"
$checksumPath = Join-Path $Pasta 'SHA256SUMS.txt'
foreach ($arquivo in @($zip, $setup, $checksumPath)) {
    if (!(Test-Path $arquivo)) { throw "Arquivo obrigatório ausente: $arquivo" }
}

$zipInfo = Get-Item -LiteralPath $zip
if ($zipInfo.Length -ne [long]$manifesto.tamanho) { throw 'O tamanho do ZIP diverge do manifesto.' }
$hashZip = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hashZip -ne ([string]$manifesto.sha256).ToLowerInvariant()) { throw 'O SHA-256 do ZIP diverge do manifesto.' }

$versaoApp = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $Pasta 'pacote\SUB.exe'))
$versaoUpdater = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $Pasta 'pacote\SUB-UPDATER.exe'))
$versaoSetup = [Diagnostics.FileVersionInfo]::GetVersionInfo($setup)
if ($versaoApp.ProductVersion -ne $versao -or $versaoUpdater.ProductVersion -ne $versao -or ([string]$versaoSetup.ProductVersion).Trim() -ne $versao) {
    throw 'As versões dos executáveis não correspondem ao manifesto.'
}

$arquivoChecksum = @{}
foreach ($linha in [IO.File]::ReadAllLines($checksumPath)) {
    if ($linha -match '\A([0-9a-fA-F]{64})\s+\*?(.+?)\s*\z') { $arquivoChecksum[$Matches[2]] = $Matches[1].ToLowerInvariant() }
}
foreach ($alvo in @($zip, $setup)) {
    $nome = Split-Path $alvo -Leaf
    $hashEsperado = $arquivoChecksum[$nome]
    $hashAtual = (Get-FileHash -LiteralPath $alvo -Algorithm SHA256).Hash.ToLowerInvariant()
    if (!$hashEsperado -or $hashAtual -ne $hashEsperado) { throw "O SHA-256 de $nome não confere com SHA256SUMS.txt." }
}

$arquivoZip = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $proibidos = @($arquivoZip.Entries | Where-Object { $_.FullName -match '(^|/)(sub\.sdf[^/]*|instituicao\.json|chave-privada\.xml)$' })
    if ($proibidos.Count -gt 0) { throw ('O ZIP contém dados ou segredo: ' + ($proibidos.FullName -join ', ')) }
    $licencaRestritiva = @($arquivoZip.Entries | Where-Object { $_.FullName -ieq 'itextsharp.dll' })
    if ($licencaRestritiva.Count -gt 0) { throw 'O ZIP contém iTextSharp, removido por sua licença AGPL.' }
    foreach ($nome in @(
        'SUB.exe',
        'SUB.exe.config',
        'SUB-UPDATER.exe',
        'System.Data.SqlServerCe.dll',
        'x86/sqlceca40.dll',
        'x86/sqlcecompact40.dll',
        'x86/sqlceme40.dll',
        'x86/sqlceqp40.dll',
        'x86/sqlcese40.dll',
        'x86/Microsoft.VC90.CRT/msvcr90.dll',
        'amd64/sqlceca40.dll',
        'amd64/sqlcecompact40.dll',
        'amd64/sqlceme40.dll',
        'amd64/sqlceqp40.dll',
        'amd64/sqlcese40.dll',
        'amd64/Microsoft.VC90.CRT/msvcr90.dll',
        'PT/System.Data.SqlServerCe.resources.dll',
        'arquivos.txt',
        'LICENSE',
        'THIRD-PARTY-NOTICES.md',
        'Resources/sub-monocromatico.png'
    )) {
        if (!($arquivoZip.Entries | Where-Object { ($_.FullName -replace '\\', '/') -eq $nome })) { throw "O ZIP não contém $nome." }
    }
} finally { $arquivoZip.Dispose() }

$sqlCePacote = Join-Path $Pasta 'pacote\System.Data.SqlServerCe.dll'
$sqlCeNome = [System.Reflection.AssemblyName]::GetAssemblyName($sqlCePacote)
if ($sqlCeNome.Version.ToString() -ne '4.0.0.1') {
    throw "A System.Data.SqlServerCe.dll empacotada tem versão $($sqlCeNome.Version), mas o deploy privado exige 4.0.0.1."
}

Write-Output "Validação local aprovada para v$versao. Assinatura: $(if (Test-Path $assinaturaPath) { 'válida' } else { 'pendente' })."
