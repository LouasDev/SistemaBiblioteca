# Avisos de dependências

O código do SUB está sob MIT. As bibliotecas distribuídas junto com o aplicativo
mantêm suas próprias licenças; consulte os links e os arquivos de licença de
cada projeto antes de redistribuir os binários.

| Dependência usada no aplicativo | Licença informada pelo projeto | Aviso |
| --- | --- | --- |
| PDFsharp 6.2.1 | MIT | [Projeto e licença](https://github.com/empira/PDFsharp) |
| ClosedXML 0.105.0 | MIT | [Projeto e licença](https://github.com/ClosedXML/ClosedXML) |
| Newtonsoft.Json 13.0.4 | MIT | [Projeto e licença](https://github.com/JamesNK/Newtonsoft.Json) |
| ZXing.Net 0.16.11 | Apache-2.0 | [Projeto e licença](https://github.com/micjahn/ZXing.Net) |
| SQL Server Compact 4.0 SP1 | Termos de redistribuição Microsoft | Consulte os arquivos `licencas-sqlce/EULA_PTB.rtf` e `licencas-sqlce/REDIST_PTB.TXT` no pacote. |

O projeto também inclui dependências transitivas de ClosedXML, PDFsharp e outras
bibliotecas NuGet. As informações completas de cada versão estão nos metadados
NuGet e nos respectivos repositórios de origem. Este inventário destaca as
bibliotecas diretamente usadas na geração de relatórios, PDFs e leitura de ISBN.

O gerador de comunicados usa PDFsharp. iTextSharp foi removido do projeto para
manter as dependências de geração de PDF compatíveis com a distribuição MIT.
