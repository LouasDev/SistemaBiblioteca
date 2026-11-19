using System;
using System.Collections.Generic;
using System.Data.SqlServerCe;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using SUB.Models;
using SUB.Utils;
using SUB.Utils.Etiquetas;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace SUB.Forms.Inicio
{
    public partial class InicioForm
    {
        private void BtnImprimirCarta_Click(object sender, EventArgs e)
        {
            // Localiza o DataGrid de Devedores
            var tabControl = panel1.Controls.Find("tabEstatisticas", true).FirstOrDefault() as TabControl;
            if (tabControl == null)
                return;
            var dgvDevedores = tabControl.TabPages[0].Controls.Find("dgvDevedores", true).FirstOrDefault() as DataGridView;
            if (dgvDevedores == null || dgvDevedores.SelectedRows.Count == 0)
            {
                MessageBox.Show("Selecione um empréstimo atrasado para gerar o comunicado.", "Atenção", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var emprestimo = dgvDevedores.SelectedRows[0].DataBoundItem as EmprestimoAtrasadoInfo;
            if (emprestimo == null)
            {
                MessageBox.Show("Não foi possível obter os dados do empréstimo.", "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // Buscar os livros em atraso do aluno
            var itens = ObterItensAtrasadosPorUsuario(emprestimo.UsuarioId);
            GerarComunicadoAtrasoPdf(emprestimo, itens);
        }

        private void GerarComunicadoAtrasoPdf(EmprestimoAtrasadoInfo devedor, List<ItemComunicadoAtraso> itens)
        {
            if (devedor == null || itens == null || itens.Count == 0)
            {
                MessageBox.Show("Não há itens em atraso para gerar o comunicado.", "Comunicado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string safeName = string.IsNullOrWhiteSpace(devedor.Nome) ? "Aluno" : string.Concat(devedor.Nome.Split(Path.GetInvalidFileNameChars()));
            var dlg = new SaveFileDialog
            {
                Filter = "PDF (*.pdf)|*.pdf",
                FileName = $"Comunicado_atraso_{safeName}.pdf"};
            if (dlg.ShowDialog() != DialogResult.OK)
                return;
            var configuracao = InstituicaoConfiguracaoStore.Carregar();
            string instituicao = string.IsNullOrWhiteSpace(configuracao?.Nome) ? "Biblioteca Escolar" : configuracao.Nome;
            DateTime agora = DateTime.Now;
            if (GlobalFontSettings.FontResolver == null)
                GlobalFontSettings.FontResolver = new SegoeUiFontResolver();

            using (var doc = new PdfDocument())
            {
                doc.Info.Title = "Notificação de devolução em atraso";
                var page = doc.AddPage();
                page.Size = PdfSharp.PageSize.A4;
                using (var gfx = XGraphics.FromPdfPage(page))
                {
                    var cinzaEscuro = XColor.FromArgb(31, 41, 55);
                    var cinzaMedio = XColor.FromArgb(75, 85, 99);
                    var borda = new XPen(XColor.FromArgb(203, 213, 225), 0.6);
                    var fundo = new XSolidBrush(XColor.FromArgb(243, 244, 246));
                    var fonteTitulo = new XFont(SegoeUiFontResolver.FamilyName, 15, XFontStyleEx.Bold);
                    var fonteDestaque = new XFont(SegoeUiFontResolver.FamilyName, 11, XFontStyleEx.Bold);
                    var fonteNormal = new XFont(SegoeUiFontResolver.FamilyName, 10.5, XFontStyleEx.Regular);
                    var fontePequena = new XFont(SegoeUiFontResolver.FamilyName, 8.5, XFontStyleEx.Regular);
                    var largura = page.Width.Point - 80;
                    var x = 40.0;
                    var y = 40.0;

                    try
                    {
                        string caminhoMarca = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "sub-monocromatico.png");
                        using (var marca = XImage.FromFile(caminhoMarca))
                            gfx.DrawImage(marca, x, y, 25, 25);
                    }
                    catch
                    {
                    }

                    gfx.DrawString("Sistema Único Bibliotecário", new XFont(SegoeUiFontResolver.FamilyName, 10.5, XFontStyleEx.Bold),
                        new XSolidBrush(cinzaEscuro), new XPoint(x + 36, y + 11));
                    gfx.DrawString(instituicao, new XFont(SegoeUiFontResolver.FamilyName, 9.5, XFontStyleEx.Regular),
                        new XSolidBrush(cinzaMedio), new XPoint(x + 36, y + 26));
                    y += 39;
                    gfx.DrawLine(borda, x, y, x + largura, y);
                    y += 25;

                    gfx.DrawString("NOTIFICAÇÃO DE DEVOLUÇÃO EM ATRASO", fonteTitulo,
                        new XSolidBrush(XColor.FromArgb(17, 24, 39)), new XRect(x, y, largura, 24), XStringFormats.TopCenter);
                    y += 38;
                    y = DesenharTextoQuebrado(gfx, "Data: " + agora.ToString("dd 'de' MMMM 'de' yyyy", new CultureInfo("pt-BR")),
                        fonteNormal, new XSolidBrush(cinzaEscuro), x, y, largura, 15) + 10;
                    y = DesenharTextoQuebrado(gfx, "À família ou ao(à) responsável legal pelo(a) estudante " + devedor.Nome +
                        (string.IsNullOrWhiteSpace(devedor.Turma) ? "." : " — Turma: " + devedor.Turma + "."),
                        fonteNormal, new XSolidBrush(cinzaEscuro), x, y, largura, 15) + 12;

                    gfx.DrawRectangle(fundo, x, y, largura, 28);
                    gfx.DrawRectangle(borda, x, y, largura, 28);
                    gfx.DrawString("PENDÊNCIA REGISTRADA", fonteDestaque, new XSolidBrush(XColor.FromArgb(52, 58, 64)),
                        new XRect(x + 9, y + 5, largura - 18, 18), XStringFormats.CenterLeft);
                    y += 42;
                    y = DesenharTextoQuebrado(gfx,
                        "Esta notificação formal registra pendência de devolução dos itens relacionados abaixo. Solicitamos a regularização junto à Biblioteca Escolar com prioridade. A pendência permanecerá registrada até a devolução dos itens ou a tratativa pela biblioteca.",
                        fonteNormal, new XSolidBrush(cinzaEscuro), x, y, largura, 15) + 18;

                    var item = itens[0];
                    var inicioCartao = y;
                    var cartaoPadding = 14.0;
                    gfx.DrawString("ITEM COM DEVOLUÇÃO EM ATRASO", new XFont(SegoeUiFontResolver.FamilyName, 9, XFontStyleEx.Bold),
                        new XSolidBrush(cinzaMedio), new XPoint(x + cartaoPadding, y + 11));
                    y += 27;
                    y = DesenharTextoQuebrado(gfx, item.Titulo ?? "Livro não identificado",
                        new XFont(SegoeUiFontResolver.FamilyName, 14, XFontStyleEx.Bold), new XSolidBrush(cinzaEscuro),
                        x + cartaoPadding, y, largura - cartaoPadding * 2, 19) + 5;
                    if (!string.IsNullOrWhiteSpace(item.Autor))
                        y = DesenharTextoQuebrado(gfx, "Autor: " + item.Autor, fonteNormal, new XSolidBrush(cinzaEscuro),
                            x + cartaoPadding, y, largura - cartaoPadding * 2, 15) + 14;

                    var celulaY = y;
                    var celulaLargura = (largura - cartaoPadding * 2 - 8) / 2;
                    gfx.DrawRectangle(fundo, x + cartaoPadding, celulaY, celulaLargura, 45);
                    gfx.DrawRectangle(fundo, x + cartaoPadding + celulaLargura + 8, celulaY, celulaLargura, 45);
                    gfx.DrawString("DEVOLUÇÃO PREVISTA", fonteDestaque, new XSolidBrush(XColor.FromArgb(52, 58, 64)),
                        new XRect(x + cartaoPadding + 9, celulaY + 6, celulaLargura - 18, 15), XStringFormats.CenterLeft);
                    gfx.DrawString(item.DataDevolucaoPrevista.ToString("dd/MM/yyyy"), fonteNormal, new XSolidBrush(cinzaEscuro),
                        new XRect(x + cartaoPadding + 9, celulaY + 24, celulaLargura - 18, 15), XStringFormats.CenterLeft);
                    gfx.DrawString("DIAS EM ATRASO", fonteDestaque, new XSolidBrush(XColor.FromArgb(52, 58, 64)),
                        new XRect(x + cartaoPadding + celulaLargura + 17, celulaY + 6, celulaLargura - 18, 15), XStringFormats.CenterLeft);
                    gfx.DrawString(item.DiasAtraso.ToString(CultureInfo.InvariantCulture), fonteNormal, new XSolidBrush(cinzaEscuro),
                        new XRect(x + cartaoPadding + celulaLargura + 17, celulaY + 24, celulaLargura - 18, 15), XStringFormats.CenterLeft);
                    y += 59;
                    gfx.DrawRectangle(borda, x, inicioCartao, largura, y - inicioCartao);
                    y += 18;

                    y = DesenharTextoQuebrado(gfx, "Atenciosamente,\nBiblioteca Escolar de " + instituicao,
                        fonteNormal, new XSolidBrush(cinzaEscuro), x, y, largura, 15) + 20;
                    gfx.DrawString("Em caso de dúvidas, procure a Biblioteca Escolar.\nGerado pelo SUB — Sistema Único Bibliotecário",
                        fontePequena, new XSolidBrush(cinzaMedio), new XRect(x, y, largura, 30), XStringFormats.TopCenter);
                }
                doc.Save(dlg.FileName);
            }

            RegistrarComunicadoAtraso(devedor.UsuarioId, instituicao, agora, itens);
            MessageBox.Show("Comunicado de atraso gerado com sucesso!", "Sucesso", MessageBoxButtons.OK, MessageBoxIcon.Information);
            try
            {
                Process.Start(dlg.FileName);
            }
            catch
            {
            }
        }

        private static double DesenharTextoQuebrado(XGraphics gfx, string texto, XFont fonte, XBrush pincel,
            double x, double y, double largura, double alturaLinha)
        {
            foreach (var paragrafo in (texto ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
            {
                var linha = string.Empty;
                foreach (var palavra in paragrafo.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var candidata = linha.Length == 0 ? palavra : linha + " " + palavra;
                    if (linha.Length > 0 && gfx.MeasureString(candidata, fonte).Width > largura)
                    {
                        gfx.DrawString(linha, fonte, pincel, new XPoint(x, y + fonte.Size));
                        y += alturaLinha;
                        linha = palavra;
                    }
                    else
                    {
                        linha = candidata;
                    }
                }

                if (linha.Length > 0)
                {
                    gfx.DrawString(linha, fonte, pincel, new XPoint(x, y + fonte.Size));
                    y += alturaLinha;
                }
            }
            return y;
        }

        private List<ItemComunicadoAtraso> ObterItensAtrasadosPorUsuario(int usuarioId)
        {
            var itens = new List<ItemComunicadoAtraso>();
            try
            {
                using (var conexao = Conexao.ObterConexao())
                {
                    conexao.Open();
                    string sql = @"
SELECT e.Id, l.Id, l.Nome, l.Autor, COALESCE(e.DataProrrogacao, e.DataDevolucao), DATEDIFF(day, COALESCE(e.DataProrrogacao, e.DataDevolucao), GETDATE())
FROM Emprestimo e
INNER JOIN Livros l ON e.LivroId = l.Id
WHERE e.Alocador = @usuarioId
  AND e.Status <> 'Devolvido'
  AND COALESCE(e.DataProrrogacao, e.DataDevolucao) < GETDATE()";
                    using (var cmd = new SqlCeCommand(sql, conexao))
                    {
                        cmd.Parameters.AddWithValue("@usuarioId", usuarioId);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                itens.Add(new ItemComunicadoAtraso { EmprestimoId = reader.GetInt32(0), LivroId = reader.IsDBNull(1) ? 0 : reader.GetInt32(1), Titulo = reader.IsDBNull(2) ? "" : reader.GetString(2), Autor = reader.IsDBNull(3) ? "" : reader.GetString(3), DataDevolucaoPrevista = reader.GetDateTime(4), DiasAtraso = Math.Max(1, reader.GetInt32(5)) });
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            return itens;
        }

        private void RegistrarComunicadoAtraso(int usuarioId, string instituicao, DateTime geradoEm, List<ItemComunicadoAtraso> itens)
        {
            using (var conexao = Conexao.ObterConexao())
            {
                conexao.Open();
                using (var transacao = conexao.BeginTransaction())
                {
                    int comunicadoId;
                    using (var inserir = new SqlCeCommand(@"INSERT INTO ComunicadosAtraso (UsuarioId, Bibliotecaria, Instituicao, GeradoEm, VersaoModelo)
VALUES (@usuario, @bibliotecaria, @instituicao, @geradoEm, @versao)", conexao, transacao))
                    {
                        inserir.Parameters.AddWithValue("@usuario", usuarioId);
                        inserir.Parameters.AddWithValue("@bibliotecaria", (object)(Sessao.NomeBibliotecariaLogada ?? "") ?? DBNull.Value);
                        inserir.Parameters.AddWithValue("@instituicao", instituicao);
                        inserir.Parameters.AddWithValue("@geradoEm", geradoEm);
                        inserir.Parameters.AddWithValue("@versao", 1);
                        inserir.ExecuteNonQuery();
                    }

                    using (var id = new SqlCeCommand("SELECT @@IDENTITY", conexao, transacao))
                        comunicadoId = Convert.ToInt32(id.ExecuteScalar());
                    foreach (var item in itens)
                        using (var inserirItem = new SqlCeCommand(@"INSERT INTO ComunicadosAtrasoItens
(ComunicadoId, EmprestimoId, LivroId, Titulo, Autor, DataDevolucaoPrevista, DiasAtraso)
VALUES (@comunicado, @emprestimo, @livro, @titulo, @autor, @devolucao, @dias)", conexao, transacao))
                        {
                            inserirItem.Parameters.AddWithValue("@comunicado", comunicadoId);
                            inserirItem.Parameters.AddWithValue("@emprestimo", item.EmprestimoId);
                            inserirItem.Parameters.AddWithValue("@livro", item.LivroId == 0 ? (object)DBNull.Value : item.LivroId);
                            inserirItem.Parameters.AddWithValue("@titulo", item.Titulo ?? "");
                            inserirItem.Parameters.AddWithValue("@autor", item.Autor ?? "");
                            inserirItem.Parameters.AddWithValue("@devolucao", item.DataDevolucaoPrevista);
                            inserirItem.Parameters.AddWithValue("@dias", item.DiasAtraso);
                            inserirItem.ExecuteNonQuery();
                        }

                    transacao.Commit();
                }
            }
        }
    }
}
