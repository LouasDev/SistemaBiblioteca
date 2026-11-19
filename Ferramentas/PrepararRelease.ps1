param(
    [ValidatePattern('\A[0-9]+\.[0-9]+\.[0-9]+\z')]
    [string]$Versao = '1.0.0',
    [string]$Notas = 'Instalador para Program Files e atualizador compatível com pastas protegidas. Quem já baixou a compilação anterior da v1.0.0 precisa baixar e instalar novamente; ela não se atualiza automaticamente para esta recompilação.',
    [string]$ChavePrivada = (Join-Path $env:USERPROFILE '.sub-releases\chave-privada.xml'),
    [string]$CompiladorInnoSetup = '',
    [string]$PastaSaidaNome = '',
    [switch]$Assinar,
    [switch]$AtualizarArtefatosLocais
)

$ErrorActionPreference = 'Stop'
$raiz = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$executavel = Join-Path $raiz 'SUB-SEEMG\bin\Release\SUB.exe'
$updater = Join-Path $raiz 'SUB-SEEMG\bin\Release\SUB-UPDATER.exe'
$metadados = [Diagnostics.FileVersionInfo]::GetVersionInfo($executavel)
$versaoBinaria = [version]$metadados.FileVersion
$versaoArquivo = $versaoBinaria.ToString(3)
if ($versaoBinaria.Revision -gt 0 -or $versaoArquivo -ne $Versao -or $metadados.ProductVersion -ne $Versao) {
    throw "A versão do executável ($versaoArquivo) não corresponde à release $Versao."
}
if (!(Test-Path $updater)) { throw 'Compile também o SUB-UPDATER em Release.' }
$metadadosAtualizador = [Diagnostics.FileVersionInfo]::GetVersionInfo($updater)
$versaoAtualizador = [version]$metadadosAtualizador.FileVersion
if ($versaoAtualizador.Revision -gt 0 -or $versaoAtualizador.ToString(3) -ne $Versao -or $metadadosAtualizador.ProductVersion -ne $Versao) {
    throw "A versão do atualizador não corresponde à release $Versao."
}

$pastaReleases = Join-Path $raiz '.artifacts\releases'
if ([string]::IsNullOrWhiteSpace($PastaSaidaNome)) {
    $destino = Join-Path $pastaReleases ('v' + $Versao)
} else {
    if ($PastaSaidaNome -notmatch '\A[A-Za-z0-9][A-Za-z0-9._-]*\z') { throw 'PastaSaidaNome deve ser somente um nome de pasta simples.' }
    $destino = Join-Path $pastaReleases $PastaSaidaNome
}
if ((Test-Path $destino) -and !$AtualizarArtefatosLocais) { throw "A pasta já existe: $destino. Use -AtualizarArtefatosLocais somente para recriar os artefatos locais desta mesma versão." }
if (Test-Path $destino) {
    $nomesPermitidos = @('pacote', ('SUB-Atualizacao-' + $Versao + '.zip'), ('SUB-Setup-' + $Versao + '.exe'), 'version.json', 'version.json.sig', 'SHA256SUMS.txt', 'RELEASE-NOTES.md', 'install-test.log', 'uninstall-test.log', 'data-before-uninstall.json')
    $extras = @(Get-ChildItem -LiteralPath $destino -Force | Where-Object { $_.Name -notin $nomesPermitidos })
    if ($extras.Count -gt 0) { throw ('A pasta de artefatos locais contém itens inesperados: ' + (($extras | ForEach-Object Name) -join ', ')) }
}
$pacote = Join-Path $destino 'pacote'
New-Item -ItemType Directory -Path $pacote -Force | Out-Null
$bin = Split-Path $executavel
Get-ChildItem $bin -File | Where-Object { $_.Extension -in '.exe', '.dll', '.config' } |
    Copy-Item -Destination $pacote -Force
if (Test-Path (Join-Path $bin 'Resources\sub-monocromatico.png')) {
    $pastaRecursos = Join-Path $pacote 'Resources'
    New-Item -ItemType Directory -Path $pastaRecursos -Force | Out-Null
    Copy-Item (Join-Path $bin 'Resources\sub-monocromatico.png') -Destination $pastaRecursos -Force
}
foreach ($obsoleto in 'itextsharp.dll', 'BouncyCastle.Cryptography.dll') {
    $caminhoObsoleto = Join-Path $pacote $obsoleto
    if (Test-Path $caminhoObsoleto) { [IO.File]::Delete($caminhoObsoleto) }
}

# Distribuição privada completa do SQL CE, para Windows de 32 e 64 bits.
$sqlCe = Join-Path $env:ProgramFiles 'Microsoft SQL Server Compact Edition\v4.0\Private'
if (!(Test-Path $sqlCe)) { throw 'SQL Server Compact 4.0 SP1 não encontrado para empacotamento.' }
Copy-Item (Join-Path $sqlCe 'System.Data.SqlServerCe.dll') -Destination $pacote -Force
foreach ($pasta in 'x86', 'amd64', 'PT') {
    $destinoPasta = Join-Path $pacote $pasta
    New-Item -ItemType Directory -Path $destinoPasta -Force | Out-Null
    Copy-Item (Join-Path (Join-Path $sqlCe $pasta) '*') -Destination $destinoPasta -Recurse -Force
}
$licencas = Join-Path $pacote 'licencas-sqlce'
New-Item -ItemType Directory -Path $licencas -Force | Out-Null
foreach ($arquivo in 'EULA_PTB.rtf', 'REDIST_PTB.TXT') {
    Copy-Item (Join-Path (Split-Path $sqlCe) $arquivo) -Destination $licencas
}

$instrucoes = @"
SUB $Versao - Sistema Único Bibliotecário

Requisitos: Windows 10/11 e .NET Framework 4.8.
Este ZIP é um pacote técnico usado exclusivamente pelo atualizador interno do SUB.
Não extraia nem execute os arquivos manualmente. Para instalar o aplicativo, use SUB-Setup-$Versao.exe disponível na página da release.
O instalador configura o .NET Framework 4.8 quando necessário.
O primeiro uso configura a instituição, a bibliotecária e as turmas.
Guarde o código de recuperação solicitado pelo assistente em local seguro.
Os dados ficam em %LOCALAPPDATA%\SUB, separados dos arquivos do aplicativo.

Código-fonte e releases: https://github.com/LouasDev/SistemaBiblioteca

$Notas
A versão $versaoArquivo exibida em Configurações corresponde à release $Versao.
Uma instalação nessa mesma versão não indicará nova atualização disponível.
"@
[IO.File]::WriteAllText((Join-Path $pacote 'LEIA-ME.txt'), $instrucoes, [Text.UTF8Encoding]::new($false))

$arquivoLicenca = Join-Path $raiz 'LICENSE'
if (Test-Path $arquivoLicenca) { Copy-Item $arquivoLicenca -Destination $pacote }
$avisos = Join-Path $raiz 'THIRD-PARTY-NOTICES.md'
if (Test-Path $avisos) { Copy-Item $avisos -Destination $pacote }

$prefixo = $pacote.TrimEnd('\') + '\'
$itensProibidos = @(Get-ChildItem $pacote -File -Recurse | Where-Object {
    $_.Name -match '^(sub\.sdf.*|instituicao\.json|chave-privada\.xml)$' -or $_.Extension -eq '.sdf'
})
if ($itensProibidos.Count -gt 0) {
    throw ('O pacote contém dados ou chave privada: ' + (($itensProibidos | ForEach-Object FullName) -join ', '))
}
$arquivos = @(Get-ChildItem $pacote -File -Recurse |
    ForEach-Object { $_.FullName.Substring($prefixo.Length) } | Sort-Object)
$arquivos += 'arquivos.txt'
[IO.File]::WriteAllLines((Join-Path $pacote 'arquivos.txt'), $arquivos, [Text.UTF8Encoding]::new($false))

$zip = Join-Path $destino ('SUB-Atualizacao-' + $Versao + '.zip')
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $zip) { [IO.File]::Delete($zip) }
[IO.Compression.ZipFile]::CreateFromDirectory($pacote, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
$zipInfo = Get-Item -LiteralPath $zip
if ($zipInfo.Length -gt 300MB) { throw 'O ZIP excede o limite de 300 MiB aceito pelo atualizador.' }
$entradas = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $sensivel = @($entradas.Entries | Where-Object { $_.FullName -match '(^|/)(sub\.sdf[^/]*|instituicao\.json|chave-privada\.xml)$' })
    if ($sensivel.Count -gt 0) { throw ('O ZIP contém arquivo proibido: ' + ($sensivel.FullName -join ', ')) }
} finally { $entradas.Dispose() }
$manifesto = [ordered]@{
    versao = $Versao
    data = (Get-Date).ToString('dd/MM/yyyy')
    url = "https://github.com/LouasDev/SistemaBiblioteca/releases/download/v$Versao/SUB-Atualizacao-$Versao.zip"
    sha256 = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    tamanho = (Get-Item -LiteralPath $zip).Length
    notas = $Notas
}
$json = Join-Path $destino 'version.json'
[IO.File]::WriteAllText($json, ($manifesto | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
$assinaturaJson = "$json.sig"
if (Test-Path $assinaturaJson) { [IO.File]::Delete($assinaturaJson) }
if ($Assinar) {
    & (Join-Path $PSScriptRoot 'AssinarManifesto.ps1') -Manifesto $json -ChavePrivada $ChavePrivada
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw 'Falha ao assinar o manifesto.' }
}

if (!$CompiladorInnoSetup) {
    $candidatos = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe')
    )
    $CompiladorInnoSetup = $candidatos | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (!$CompiladorInnoSetup -or !(Test-Path $CompiladorInnoSetup)) {
    throw 'Inno Setup não encontrado. Instale a versão 6 ou 7 e execute PrepararRelease.ps1 novamente.'
}
$setup = Join-Path $destino ('SUB-Setup-' + $Versao + '.exe')
if (Test-Path $setup) { [IO.File]::Delete($setup) }
& $CompiladorInnoSetup "/DAppVersion=$Versao" "/DAppSource=$pacote" "/DOutputDir=$destino" "/DOutputBaseFilename=SUB-Setup-$Versao" (Join-Path $PSScriptRoot 'Instalador.iss')
if ($LASTEXITCODE -ne 0 -or !(Test-Path $setup)) { throw 'Falha ao compilar o instalador Inno Setup.' }

$linhasHash = @(
    ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + (Split-Path $zip -Leaf)),
    ((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + (Split-Path $setup -Leaf))
)
[IO.File]::WriteAllLines((Join-Path $destino 'SHA256SUMS.txt'), $linhasHash, [Text.UTF8Encoding]::new($false))
$notasRelease = @"
# SUB $Versao

Esta atualização recompila a versão $Versao com instalador para Windows.

- O instalador coloca o SUB em Program Files e cria atalhos comuns do Menu Iniciar e da Área de Trabalho.
- Os dados continuam separados por conta em `%LOCALAPPDATA%\SUB`; desinstalar o aplicativo não os apaga.
- Se o .NET Framework 4.8 estiver ausente, o instalador baixa o runtime oficial da Microsoft. Essa etapa requer internet.
- O arquivo `SUB-Atualizacao-$Versao.zip` é usado exclusivamente pelo atualizador interno; não deve ser extraído para instalar o SUB.
- As atualizações internas são iniciadas manualmente pelo aplicativo, pedem elevação ao atualizar arquivos em Program Files e revalidam manifesto assinado e hash do pacote.

**Reinstalação necessária:** quem já baixou a compilação anterior da v$Versao precisa baixar e executar este instalador novamente. O atualizador interno não detecta outra compilação que também informa $Versao.

O instalador não tem assinatura Authenticode. O Windows pode exibir um aviso antes da execução; confira o SHA-256 publicado em `SHA256SUMS.txt`.
"@
[IO.File]::WriteAllText((Join-Path $destino 'RELEASE-NOTES.md'), $notasRelease, [Text.UTF8Encoding]::new($false))

Write-Output "Pacote técnico de atualização preparado: $zip"
Write-Output "Instalador preparado: $setup"
if (!$Assinar) { Write-Output "Manifesto sem assinatura. Envie somente version.json ao responsável pela chave original para gerar version.json.sig." }
