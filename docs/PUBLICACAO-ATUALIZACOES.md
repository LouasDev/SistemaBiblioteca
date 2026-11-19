# Publicação de atualizações

[Voltar ao README](../README.md) · [Guia de desenvolvimento](DESENVOLVIMENTO.md)

O código-fonte e os pacotes do SUB compartilham o repositório público
`LouasDev/SistemaBiblioteca`. Não é necessário criar um repositório separado.

O aplicativo consulta:

`https://github.com/LouasDev/SistemaBiblioteca/releases/latest/download/version.json`

Enquanto não houver uma release com esse arquivo, a consulta deve informar HTTP 404.
A versão instalada não precisa ter sido publicada anteriormente no GitHub.

## Padrão obrigatório de versão

Use sempre **MAJOR.MINOR.PATCH**, com três números, por exemplo `1.0.2`.
O campo `versao` do manifesto não aceita quarto componente, prefixo `v`,
sufixos de teste ou metadados de build. A tag do GitHub usa `v1.0.2` como
identificador da release; o nome do pacote será `SUB-Atualizacao-1.0.2.zip`.

Telas, mensagens e registros de atualização usam a mesma representação.
O Windows e o CLR podem representar a versão binária internamente com um
quarto zero; o aplicativo normaliza esses metadados sem mudar a versão pública.
Uma revisão binária diferente de zero não é descartada silenciosamente.

As notas das releases já publicadas registram o comportamento daquela época.

## Preparação do pacote

1. Em `SUB-SEEMG/Properties/AssemblyInfo.cs`, atualize `AssemblyFileVersion` e
   `AssemblyInformationalVersion`, por exemplo de `1.0.1` para `1.0.2`. Atualize
   também `ApplicationVersion` em `SUB.csproj` e as versões em
   `SUB-UPDATER/SUB-UPDATER.csproj`. Mantenha a identidade `AssemblyVersion`
   conforme a orientação do arquivo.
2. Compile a solução com a configuração de distribuição `1.0` e compile
   explicitamente o `SUB-UPDATER` em `Release`: na solução, a configuração `1.0`
   do atualizador ainda está mapeada para `Debug`.
3. Prepare `SUB-Atualizacao-X.Y.Z.zip` contendo `SUB.exe`, `SUB.exe.config`,
   `SUB-UPDATER.exe` e todas as dependências necessárias. Os executáveis ficam na
   raiz do pacote. Esse ZIP é exclusivo do atualizador interno e não deve ser
   extraído para instalar o aplicativo; a instalação usa `SUB-Setup-X.Y.Z.exe`.
4. Não inclua banco, `instituicao.json`, chave privada nem pastas de dados locais.
5. Calcule o SHA-256 e o tamanho em bytes do ZIP. O limite aceito é 300 MiB.

No Developer PowerShell do Visual Studio, a partir da raiz do repositório:

```powershell
msbuild .\SUB-SEEMG\SUB-SEEMG.sln /t:Build /p:Configuration=1.0
msbuild .\SUB-SEEMG\SUB-UPDATER\SUB-UPDATER.csproj /t:Build /p:Configuration=Release
```

Após compilar e conferir as versões, `Ferramentas\PrepararRelease.ps1` monta o
ZIP, o instalador Inno Setup, o manifesto e os hashes. A assinatura é separada
para que a chave privada não precise ser transferida. Para uma versão de destino
`1.0.2` já aplicada aos executáveis:

```powershell
.\Ferramentas\PrepararRelease.ps1 -Versao 1.0.2 -Notas 'Descreva as mudanças efetivas desta versão.'
```

Esse comando gera arquivos em `.artifacts\releases\v1.0.2` e não publica no
GitHub. Ele recusa uma pasta de destino já existente e divergências de versão.
O arquivo `version.json` deve ser enviado ao responsável pela chave original
para assinar localmente com `Ferramentas\AssinarManifesto.ps1`. Esse script
confere que a chave corresponde à chave pública embutida no aplicativo. Depois,
devolva `version.json.sig` sem editar o JSON.

O instalador requer Inno Setup 6 ou 7 e instala o SUB em Program Files com
atalhos comuns do Menu Iniciar e da Área de Trabalho. Se o .NET Framework 4.8
estiver ausente, o setup baixa o instalador Web oficial da Microsoft. A
desinstalação preserva `%LOCALAPPDATA%\SUB`.

### Fluxo de atualização usado pela escola

Na rotina diária, a equipe atualiza pelo próprio SUB: em Configurações, verifica
se há uma versão nova, lê as novidades e escolhe **Baixar e atualizar**. O app
mostra o andamento e permite cancelar o download. Quando o pacote estiver pronto,
o Windows solicita autorização administrativa para substituir os arquivos em
Program Files. Com a autorização, o SUB fecha, aplica a atualização e reabre
sozinho; não é preciso executar o setup. Se a autorização for cancelada, nada é
aplicado, o SUB continua aberto e uma nova tentativa reaproveita o pacote já
validado.

## Manifesto e assinatura

Crie `version.json` com os valores reais do pacote. O exemplo abaixo precisa ter
`sha256` e `tamanho` substituídos antes da assinatura:

```json
{
  "versao": "1.0.2",
  "data": "26/10/2026",
  "url": "https://github.com/LouasDev/SistemaBiblioteca/releases/download/v1.0.2/SUB-Atualizacao-1.0.2.zip",
  "sha256": "SUBSTITUIR_PELO_SHA256_DO_ZIP",
  "tamanho": 0,
  "notas": "Correções e melhorias desta versão."
}
```

Na raiz do projeto, assine com:

```powershell
.\Ferramentas\AssinarManifesto.ps1 -Manifesto .\version.json
```

A chave privada deve corresponder à chave pública embutida em
`SUB-SEEMG/Utils/AtualizacaoService.cs`. A assinatura permanece necessária mesmo
com o código aberto: ela identifica os pacotes oficiais. A chave privada fica
fora do repositório e não deve ser anexada à release. Não gere outra chave para
cada versão; isso invalida a confiança dos aplicativos já distribuídos.

Não edite o JSON depois de assiná-lo. Se precisar alterá-lo, assine novamente.

## Publicação e teste

Publique uma release com a tag usada na URL do manifesto e anexe:

- `SUB-Atualizacao-1.0.2.zip` (pacote técnico do atualizador interno; não instalar manualmente)
- `SUB-Setup-1.0.2.exe`
- `SHA256SUMS.txt`
- `version.json`
- `version.json.sig`

O SHA-256 do ZIP também deve corresponder ao campo `sha256` do manifesto. Para
substituir os assets de uma versão já publicada, avise nas notas que downloads
anteriores precisam ser instalados novamente: compilações diferentes com a
mesma versão não são detectadas como atualização automática.

Para o endereço padrão do aplicativo, use uma release publicada como Latest.
Para testar uma pré-release, altere `ManifestoAtualizacaoUrl` somente no
`SUB.exe.config` da cópia de teste para a URL específica da tag:

`https://github.com/LouasDev/SistemaBiblioteca/releases/download/v1.0.2/version.json`

Teste com uma versão instalada inferior à publicada: verifique a detecção,
o download, o reinício e a nova versão exibida em Configurações. A tag, sozinha,
não altera a versão do executável.

Use outro usuário do Windows ou uma máquina virtual para isolar também os dados.
Copiar o aplicativo para outra pasta não isola `%LOCALAPPDATA%/SUB`.

Antes de anunciar uma versão como MIT, confira o arquivo
[`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) e inclua os avisos das
dependências distribuídas no pacote.

Para testes manuais, consulte o [roteiro da interface do atualizador](../Ferramentas/Testes/roteiro-teste-etapaD.md).
