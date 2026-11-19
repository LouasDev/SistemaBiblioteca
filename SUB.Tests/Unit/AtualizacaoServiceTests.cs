using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SUB.Tests.Infrastructure;
using SUB.Utils;

namespace SUB.Tests.Unit
{
    [TestClass]
    [TestCategory("P1")]
    public class AtualizacaoServiceTests
    {
        [TestMethod]
        public void PacoteLocalConfere_AceitaSomenteTamanhoEHashEsperados()
        {
            using (var workspace = new TestTempWorkspace())
            {
                string caminho = workspace.CreateFile("SUB-Atualizacao-1.0.1.zip", "pacote valido");
                long tamanho = new FileInfo(caminho).Length;
                string hash = AtualizacaoService.CalcularSha256(caminho);

                Assert.IsTrue(AtualizacaoService.PacoteLocalConfere(caminho, tamanho, hash));
                Assert.IsFalse(AtualizacaoService.PacoteLocalConfere(caminho, tamanho + 1, hash));
                Assert.IsFalse(AtualizacaoService.PacoteLocalConfere(caminho, tamanho, new string('0', 64)));
                Assert.IsFalse(AtualizacaoService.PacoteLocalConfere(Path.Combine(workspace.Root, "inexistente.zip"), tamanho, hash));
            }
        }
    }
}
