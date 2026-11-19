<div align="center">

<img src="SUB-SEEMG/Resources/sub-200x200px.png" alt="Logotipo do SUB" width="120">

# SUB — Sistema Único Bibliotecário

**Gestão de bibliotecas escolares, do acervo à circulação.**

![Plataforma: Windows](https://img.shields.io/badge/Plataforma-Windows-1F487E?style=flat-square)
![Tecnologia: .NET Framework 4.8](https://img.shields.io/badge/.NET_Framework-4.8-512BD4?style=flat-square)
![Status: versão 1.0.0](https://img.shields.io/badge/Status-1.0.0-2D6A4F?style=flat-square)

</div>

[O projeto](#sobre-o-projeto) · [Funcionalidades](#funcionalidades) · [Primeiros passos](#primeiros-passos) · [Tecnologias](#tecnologias) · [Documentação](#documentacao) · [Contribuição](#contribuicao) · [Equipe](#equipe-do-projeto) · [Agradecimentos](#agradecimentos)

---

<a id="sobre-o-projeto"></a>

## Sobre o projeto

O **SUB** reúne acervo, usuários, empréstimos e relatórios em uma aplicação para Windows. Desenvolvido para apoiar a rotina das bibliotecas escolares, busca facilitar o atendimento, a organização do acervo e o acompanhamento da circulação de livros na comunidade escolar.

Cada instalação possui sua própria base de dados e identidade institucional. As atividades principais funcionam **sem conexão com a internet**, com armazenamento local. A busca opcional de informações por ISBN e a consulta de atualizações utilizam conexão.

O pacote público é distribuído pelas [Releases](https://github.com/LouasDev/SistemaBiblioteca/releases). A instalação é local e cada conta do Windows mantém seus próprios dados.

<a id="funcionalidades"></a>

## Funcionalidades

| Área | O que o sistema oferece |
| --- | --- |
| **Acervo** | Cadastro, edição e consulta de livros, controle de quantidades, códigos de barras e busca opcional por ISBN. |
| **Usuários e turmas** | Gestão dos participantes da biblioteca, ativação e desativação de cadastros e mapeamento anual de turmas. |
| **Circulação** | Empréstimos, devoluções, atendimento rápido, prorrogações e acompanhamento de pendências. |
| **Relatórios** | Consultas operacionais, exportação para Excel e geração de documentos e etiquetas em PDF. |
| **Personalização** | Nome, logotipo e tema da instituição, definidos no primeiro uso e nas configurações. |
| **Administração** | Acesso de bibliotecários, recuperação por código mestre, atualizações pelo GitHub e reset com dupla verificação. |

O painel é acessado pelo perfil **Bibliotecário(a)**. Alunos, professores e demais usuários são cadastrados como participantes da circulação.

<a id="primeiros-passos"></a>

## Primeiros passos

**Requisitos para uso:** Windows 10 ou 11. O instalador configura o .NET Framework 4.8 quando ele ainda não está disponível e precisa de internet nessa etapa.

1. Baixe `SUB-Setup-X.Y.Z.exe` em [Releases](https://github.com/LouasDev/SistemaBiblioteca/releases) e execute o instalador.
2. Confirme a instalação administrativa. O SUB será instalado em `Program Files`, com atalhos do Menu Iniciar e da Área de Trabalho para todos os usuários do computador.
3. Siga o assistente para configurar a instituição e criar a primeira conta de bibliotecário.
4. Guarde o **TXT de recuperação** em local seguro: ele é necessário para recuperação de senha e autorização do reset.

O arquivo `SUB-Atualizacao-X.Y.Z.zip` é usado exclusivamente pelo atualizador interno. Não o extraia nem execute seus arquivos para instalar o aplicativo.

Os arquivos **Source code** do GitHub precisam ser compilados. Para executar a partir do código-fonte, consulte o [guia de desenvolvimento](docs/DESENVOLVIMENTO.md).

### Dados e atualizações

Os dados ficam em `%LOCALAPPDATA%\SUB`, separados por conta do Windows. Desinstalar o programa remove os arquivos e atalhos instalados, mas preserva esses dados. O reset apaga definitivamente a área da conta atual, incluindo configurações e backups locais, após as verificações e a confirmação final.

As versões seguem o padrão **`0.0.0`**, como `1.0.2`. Para atualizar, abra **Configurações → Verificar atualizações**, leia as novidades e escolha **Baixar e atualizar**. A tela acompanha o download e permite cancelá-lo. Quando o pacote estiver pronto, o Windows pedirá autorização administrativa; depois, o SUB fecha por alguns instantes e abre sozinho já atualizado. Se a autorização for cancelada, o SUB continua aberto e você pode tentar novamente mais tarde. Não é necessário abrir o instalador para atualizar. Alterações no código-fonte só chegam às escolas quando uma nova versão é publicada.

<a id="tecnologias"></a>

## Tecnologias

<p align="center">
  <a href="https://skillicons.dev">
    <img src="https://skillicons.dev/icons?i=cs,dotnet" alt="C# e .NET Framework" />
  </a>
</p>

| Aplicação | Tecnologias utilizadas |
| --- | --- |
| **Linguagem e plataforma** | C# · .NET Framework 4.8 |
| **Interface** | Windows Forms · controles personalizados |
| **Banco de dados local** | SQL Server Compact 4.0 · ADO.NET |
| **Planilhas** | ClosedXML |
| **Documentos PDF** | PDFsharp |
| **Códigos de barras** | ZXing.Net |
| **Configurações e manifestos JSON** | Newtonsoft.Json |

<a id="documentacao"></a>

## Documentação

- [Índice completo e situação dos documentos](docs/README.md)
- [Funcionamento atual e regras do sistema](docs/CONTRATO-FUNCIONAL-INSTALACAO-LOCAL.md)
- [Desenvolvimento, compilação e testes](docs/DESENVOLVIMENTO.md)
- [Reset local e exclusão de dados](docs/RESET-LOCAL.md)
- [Versionamento e publicação de atualizações](docs/PUBLICACAO-ATUALIZACOES.md)

<a id="contribuicao"></a>

## Contribuição

Sugestões e relatos de problemas são bem-vindos nas [issues](https://github.com/LouasDev/SistemaBiblioteca/issues). Para contribuir com código, abra um pull request com a descrição da mudança e das verificações realizadas. Não inclua dados pessoais, bancos reais ou credenciais.

<a id="equipe-do-projeto"></a>

## Equipe do projeto

Alunos responsáveis pelo sistema original e pela construção do SUB, conforme os créditos do painel **Sobre**. As contribuições abaixo registram as principais frentes assumidas pela equipe durante o desenvolvimento.

| Integrante | Contribuições registradas |
| --- | --- |
| [Renato Monteiro](https://github.com/renato0x) | Desenvolvimento front-end e back-end, com atuação nas telas de cadastro de usuários, empréstimos e cadastro de livros. |
| [Luis Gustavo](https://github.com/LouasDev) | Desenvolvimento front-end e back-end, incluindo login, devoluções e regras de negócio. |
| [Ithalo Pimentel](https://github.com/Ithaloluzdepanela) | Gestão do projeto e documentação, incluindo a organização inicial do repositório e a documentação de uso, instalação e regras de negócio. |

<p align="center">
  <a href="https://github.com/renato0x"><img src="assets/contribuicoes/renato0x.svg" width="32%" alt="Card de contribuição de renato0x no SistemaBiblioteca."></a>
  <a href="https://github.com/LouasDev"><img src="assets/contribuicoes/LouasDev.svg" width="32%" alt="Card de contribuição de LouasDev no SistemaBiblioteca."></a>
  <a href="https://github.com/Ithaloluzdepanela"><img src="assets/contribuicoes/Ithaloluzdepanela.svg" width="32%" alt="Card de contribuição de Ithaloluzdepanela no SistemaBiblioteca."></a>
</p>


Veja também o [histórico de contribuidores](https://github.com/LouasDev/SistemaBiblioteca/graphs/contributors) do repositório.

<a id="agradecimentos"></a>

## Agradecimentos

Agradecemos à **Escola Estadual Professor Gastão Valle** pelo apoio ao projeto e pelo incentivo à construção de uma solução voltada à comunidade escolar.

Aos professores e tutores **Fernando Junior** e **Antônio Carlos Ramos Filho**, nosso agradecimento pela orientação e pelo apoio ao longo do desenvolvimento.

Agradecemos também à **Secretaria de Estado de Educação de Minas Gerais (SEEMG)** por todo o apoio ao projeto e à iniciativa de seus participantes.

## Licença

O código do projeto está sob [MIT](LICENSE). As dependências mantêm suas próprias licenças; veja [Avisos de dependências](THIRD-PARTY-NOTICES.md).
