// Auxiliar de teste da Etapa D - interface de atualizacao no ConfiguracaoForm.
// Compilado pelo harness test-etapaD.ps1 (csc do framework, C# 5, sem NuGet).
// Uso: TesteFormD.exe <caminho completo de SUB.exe>
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using SUB.Forms.Configuracoes;
using SUB.Models;
using SUB.Utils;

class TesteFormD
{
    static int falhas;
    static string dirBin;
    static ConfiguracaoForm form;
    static bool somenteRepositorio;

    // O JIT resolve as referencias do Main no momento da compilacao do metodo,
    // antes de qualquer instrucao executar. Por isso o Main so registra o
    // AssemblyResolve e delega: os tipos do SUB so sao resolvidos quando
    // Executar for compilado (ao ser chamado), ja com o handler ativo.
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.WriteLine("FALHOU uso: TesteFormD.exe <caminho SUB.exe>");
            Environment.Exit(2);
        }

        dirBin = Path.GetDirectoryName(Path.GetFullPath(args[0]));
        somenteRepositorio = args.Length > 1 && args[1] == "--repositorio";
        AppDomain.CurrentDomain.AssemblyResolve += Resolver;
        Executar();
    }

    static void Executar()
    {
        Application.EnableVisualStyles();
        if (somenteRepositorio)
        {
            TestarRepositorioDeAtualizacao();
            Environment.Exit(falhas == 0 ? 0 : 1);
        }

        try
        {
            TestarConstrutor();
            TestarControlesDoDesigner();
            TestarEstadoInicial();
            TestarHierarquiaDoLayout();
            TestarOnShownEVersao();
            TestarDimensoesEBinding();
            TestarTemaAplicado();
            TestarHelpers();
            TestarPopupNovidades();
            TestarPersistenciaNovidades();
            TestarRepositorioDeAtualizacao();

            string chave = LerChavePrivada();
            if (chave == null)
            {
                Console.WriteLine("SKIP verificar-novo/verificar-atual: chave privada ausente em ~/.sub-releases");
            }
            else
            {
                TestarVerificarVersaoNova(chave);
                TestarVerificarVersaoAtual(chave);
            }
            TestarVerificarAssinaturaInvalida();
            TestarVerificarSemInternet();
            TestarVerificar404Amigavel();
        }
        catch (Exception ex)
        {
            falhas++;
            Console.WriteLine("FALHOU erro-inesperado: " + ex);
        }
        finally
        {
            try { if (form != null) form.Close(); } catch { }
            Application.DoEvents();
        }

        Console.WriteLine(falhas == 0 ? "TODOS OS TESTES PASSARAM" : falhas + " TESTE(S) FALHARAM");
        Environment.Exit(falhas);
    }

    static void TestarPopupNovidades()
    {
        using (var popup = new NovidadesAtualizacaoForm())
        {
            var manifesto = new AtualizacaoManifesto { Versao = "1.2.3", Data = "2026-10-27",
                Notas = "Melhorias nesta atualização:\n• Empréstimos mais rápidos.\n• Correções e melhorias na biblioteca." };
            popup.CarregarNovidades(manifesto, true);
            var notas = (RichTextBox)popup.Controls.Find("rtbNovidades", true)[0];
            var continuar = (Button)popup.Controls.Find("btnContinuar", true)[0];
            var fechar = (Button)popup.Controls.Find("btnFechar", true)[0];
            var subtitulo = (Label)popup.Controls.Find("lblSubtitulo", true)[0];
            bool subtituloCabe = TextRenderer.MeasureText(subtitulo.Text, subtitulo.Font,
                new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width <= subtitulo.Width;
            Verificar("popup-notas-texto-seguro", notas.ReadOnly && !notas.DetectUrls && notas.Text == manifesto.Notas,
                "as notas devem ser texto simples e somente leitura");
            Verificar("popup-confirmacao-atualizacao", continuar.DialogResult == DialogResult.OK &&
                fechar.DialogResult == DialogResult.Cancel && popup.AcceptButton == continuar &&
                continuar.Text == "Baixar e atualizar" && subtitulo.Text.Contains("Windows") && subtituloCabe,
                "as notas devem explicar o fluxo, caber no cabecalho e oferecer uma unica confirmacao antes do download");
            Rectangle posicao = notas.Bounds;
            foreach (var tema in ThemeManager.Presets)
            {
                popup.AplicarTema(tema.PrimaryColor);
                Verificar("popup-tema-" + tema.Name,
                    popup.Controls.Find("pnlHeader", true)[0].BackColor == tema.PrimaryColor && notas.Bounds == posicao,
                    "tema deve preservar o layout editavel no Designer");
            }
            popup.AplicarTema(ThemeManager.DefaultColor);
            popup.CarregarNovidades(new AtualizacaoManifesto { Versao = "1.2.3" }, false, true);
            Verificar("popup-instalado-sem-notas", !continuar.Visible && popup.AcceptButton == fechar &&
                notas.Text.Contains("Não foram informadas"), "a versao instalada deve permitir apenas consultar");
            manifesto.Notas = new string('A', 5000);
            popup.CarregarNovidades(manifesto);
            Verificar("popup-notas-limitadas", notas.Text.Length < 4100 && notas.Text.Contains("[notas truncadas]"),
                "notas extensas devem ter limite");
        }
    }

    static object ChamarStore(object store, string metodo, params object[] args)
    {
        return store.GetType().GetMethod(metodo, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(store, args);
    }

    static void TestarPersistenciaNovidades()
    {
        string pasta = Path.GetFullPath(Path.Combine(dirBin, "..", "..", "..", "artifacts",
            "novidades-store-" + Guid.NewGuid().ToString("N")));
        var tipo = typeof(ConfiguracaoForm).Assembly.GetType("SUB.Utils.NovidadesAtualizacaoStore");
        object store = Activator.CreateInstance(tipo, BindingFlags.Instance | BindingFlags.NonPublic,
            null, new object[] { pasta }, null);
        Verificar("novidades-sem-pendencia", ChamarStore(store, "ObterDaVersao", "1.2.3") == null,
            "primeiro uso nao deve abrir aviso de atualizacao");
        ChamarStore(store, "Preparar", new AtualizacaoManifesto { Versao = "1.2.3", Notas = "Correções" });
        Verificar("novidades-aguardam-versao-instalada", ChamarStore(store, "ObterDaVersao", "1.2.2") == null,
            "atualizacao cancelada ou rollback nao pode abrir novidades da versao nova");
        object registro = ChamarStore(store, "ObterDaVersao", "1.2.3");
        Verificar("novidades-pendentes-apos-reinicio", registro != null &&
            !(bool)registro.GetType().GetProperty("Exibida").GetValue(registro, null), "notas devem sobreviver ao reinicio");
        ChamarStore(store, "MarcarExibida", "1.2.3");
        registro = ChamarStore(store, "ObterDaVersao", "1.2.3");
        Verificar("novidades-exibidas-uma-vez", registro != null &&
            (bool)registro.GetType().GetProperty("Exibida").GetValue(registro, null), "notas lidas nao devem abrir novamente");
        Verificar("novidades-disponiveis-para-reconsulta", registro != null &&
            ((AtualizacaoManifesto)registro.GetType().GetProperty("Manifesto").GetValue(registro, null)).Notas == "Correções",
            "o botao deve poder reabrir as notas instaladas sem internet");
        File.WriteAllText(Path.Combine(pasta, "novidades-atualizacao.json"), "{ arquivo incompleto");
        Verificar("novidades-corrompidas-nao-travam-inicio", ChamarStore(store, "ObterDaVersao", "1.2.3") == null,
            "dados de notas invalidos nao podem impedir abrir o aplicativo");
    }

    static Assembly Resolver(object sender, ResolveEventArgs e)
    {
        try
        {
            string nome = new AssemblyName(e.Name).Name;
            string dll = Path.Combine(dirBin, nome + ".dll");
            if (File.Exists(dll))
                return Assembly.LoadFrom(dll);
            string exe = Path.Combine(dirBin, nome + ".exe");
            if (File.Exists(exe))
                return Assembly.LoadFrom(exe);
        }
        catch { }
        return null;
    }

    static void Ok(string nome)
    {
        Console.WriteLine("PASS " + nome);
    }

    static void Falhou(string nome, string motivo)
    {
        falhas++;
        Console.WriteLine("FALHOU " + nome + ": " + motivo);
    }

    static void Verificar(string nome, bool condicao, string motivo)
    {
        if (condicao) Ok(nome);
        else Falhou(nome, motivo);
    }

    static object Campo(string nome)
    {
        var info = typeof(ConfiguracaoForm).GetField(nome,
            BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        if (info == null)
            throw new Exception("campo " + nome + " nao encontrado");
        return info.GetValue(form);
    }

    static T Campo<T>(string nome)
    {
        return (T)Campo(nome);
    }

    static void TestarConstrutor()
    {
        try
        {
            form = new ConfiguracaoForm();
            form.ShowInTaskbar = false;
            Ok("construtor-sem-banco-e-sem-rede");
        }
        catch (Exception ex)
        {
            Falhou("construtor-sem-banco-e-sem-rede", ex.Message);
            throw;
        }
    }

    static void TestarControlesDoDesigner()
    {
        string[] nomes =
        {
            "Titulo", "grpInstituicao",
            "lblNome", "c", "lblCor", "cbTemas",
            "pnlCorPreview", "grpAtualizacao",
            "lblVersaoAtual", "lblStatusAtualizacao",
            "btnVerificar", "pbVerificando", "btnNovidades",
            "btnAtualizar", "btnCancelarDownload", "pbDownload",
            "btnSalvar"
        };

        int ausentes = 0;
        foreach (string nome in nomes)
        {
            object valor = null;
            try { valor = Campo(nome); } catch { }
            if (valor == null)
            {
                ausentes++;
                Console.WriteLine("   campo ausente: " + nome);
            }
        }
        Verificar("controles-no-designer", ausentes == 0, ausentes + " campo(s) ausente(s)");

        Verificar("tipos-dos-botoes-de-atualizacao",
            Campo("btnVerificar") is CustomButton &&
            Campo("btnAtualizar") is CustomButton &&
            Campo("btnCancelarDownload") is CustomButton,
            "botoes da secao de atualizacao devem ser CustomButton");
        Verificar("notas-fora-das-configuracoes", form.Controls.Find("txtNotasVersao", true).Length == 0,
            "as notas devem estar somente no popup");

        // Requisito do usuario: layout plano, sem aninhamento de Flow/TableLayoutPanel
        // (dificultava mover/redimensionar cada controle no Designer do Visual Studio).
        int paineisDeFluxo = 0;
        foreach (var campo in typeof(ConfiguracaoForm).GetFields(
            BindingFlags.NonPublic | BindingFlags.Instance))
        {
            if (campo.FieldType == typeof(FlowLayoutPanel) ||
                campo.FieldType == typeof(TableLayoutPanel))
                paineisDeFluxo++;
        }
        Verificar("sem-flowlayoutpanel-nem-tablelayoutpanel", paineisDeFluxo == 0,
            paineisDeFluxo + " painel(is) de fluxo/tabela encontrado(s)");
    }

    static void TestarEstadoInicial()
    {
        var btnAtualizar = Campo<Button>("btnAtualizar");
        var btnCancelarDownload = Campo<Button>("btnCancelarDownload");
        var pbDownload = Campo<ProgressBar>("pbDownload");
        var pbVerificando = Campo<ProgressBar>("pbVerificando");
        var btnNovidades = Campo<Button>("btnNovidades");
        var cbTemas = Campo<ComboBox>("cbTemas");
        var btnVerificar = Campo<Button>("btnVerificar");

        Verificar("estado-inicial-oculto",
            !btnAtualizar.Visible && !btnCancelarDownload.Visible &&
            !pbDownload.Visible && !pbVerificando.Visible,
            "btnAtualizar/btnCancelarDownload/pbDownload/pbVerificando devem iniciar ocultos");

        Verificar("novidades-desabilitadas-sem-notas", !btnNovidades.Enabled,
            "nao deve abrir novidades sem manifesto verificado ou notas instaladas");

        Verificar("combo-temas-dropdownlist", cbTemas.DropDownStyle == ComboBoxStyle.DropDownList,
            "cbTemas deve ser DropDownList");
        Verificar("verificar-habilitado", btnVerificar.Enabled, "btnVerificar deve iniciar habilitado");
        Verificar("textos-botoes",
            btnVerificar.Text.StartsWith("Verificar") &&
            btnAtualizar.Text == "Atualizar agora" &&
            btnCancelarDownload.Text == "Cancelar download",
            "textos dos botoes da secao de atualizacao");
    }

    static void TestarHierarquiaDoLayout()
    {
        var grpInstituicao = Campo<Control>("grpInstituicao");
        var grpAtualizacao = Campo<Control>("grpAtualizacao");
        var lblTitulo = Campo<Control>("Titulo");
        var txtNome = Campo<Control>("c");
        var btnNovidades = Campo<Control>("btnNovidades");
        var btnAtualizar = Campo<Control>("btnAtualizar");

        Verificar("secoes-filhas-diretas-do-form",
            form.Controls.Contains(grpInstituicao) &&
            form.Controls.Contains(grpAtualizacao) &&
            form.Controls.Contains(lblTitulo) &&
            grpInstituicao.Controls.Contains(txtNome) &&
            grpAtualizacao.Controls.Contains(btnNovidades),
            "secoes devem ser filhas diretas do form, com os controles dentro do GroupBox");

        Verificar("botoes-atualizacao-no-groupbox",
            grpAtualizacao.Controls.Contains(btnAtualizar) &&
            grpAtualizacao.Controls.Contains(Campo<Control>("btnCancelarDownload")) &&
            grpAtualizacao.Controls.Contains(Campo<Control>("pbDownload")) &&
            grpAtualizacao.Controls.Contains(Campo<Control>("btnVerificar")),
            "btnVerificar/btnAtualizar/btnCancelarDownload/pbDownload devem estar em grpAtualizacao");

        Verificar("sem-copias-inertes", grpAtualizacao.Controls.Count == 8,
            "a secao deve conter apenas os oito controles funcionais");

        int versao = grpAtualizacao.Controls.Find("lblVersaoAtual", false)[0].TabIndex;
        int status = grpAtualizacao.Controls.Find("lblStatusAtualizacao", false)[0].TabIndex;
        int verificar = grpAtualizacao.Controls.Find("btnVerificar", false)[0].TabIndex;
        int notas = grpAtualizacao.Controls.Find("btnNovidades", false)[0].TabIndex;
        int atualizar = grpAtualizacao.Controls.Find("btnAtualizar", false)[0].TabIndex;
        int cancelar = grpAtualizacao.Controls.Find("btnCancelarDownload", false)[0].TabIndex;
        Verificar("tabindex-logico",
            versao < status && status < verificar && verificar < notas &&
            notas < atualizar && atualizar < cancelar,
            "TabIndex: versao < status < verificar < notas < atualizar < cancelar");
    }

    static void TestarOnShownEVersao()
    {
        form.Opacity = 0;
        form.Show();
        Application.DoEvents();

        var lblVersao = Campo<Label>("lblVersaoAtual");
        string esperado = AtualizacaoService.VersaoAtual();
        Verificar("onshoud-preenche-versao",
            lblVersao.Text.Contains(esperado),
            "lblVersaoAtual deveria conter a versao 0.0.0 (" + lblVersao.Text + ")");
    }

    static void TestarDimensoesEBinding()
    {
        var grpInst = Campo<Control>("grpInstituicao");
        var grpAtual = Campo<Control>("grpAtualizacao");
        var txtNome = Campo<Control>("c");
        var cbTemas = Campo<Control>("cbTemas");
        var pnlCor = Campo<Control>("pnlCorPreview");
        var btnSalvar = Campo<Control>("btnSalvar");

        // Regressao da Etapa D: GroupBox.AutoSize nao cresce com filho Dock=Fill,
        // o que colapsava a secao Instituicao e escondia nome/tema.
        Verificar("dimensoes-secao-instituicao",
            grpInst.Height >= 100 && txtNome.Height >= 20 && cbTemas.Height >= 20 &&
            pnlCor.Height >= 30 && txtNome.Visible && btnSalvar.Visible,
            "grpInst=" + grpInst.Height + " txtNome=" + txtNome.Height +
            " cbTemas=" + cbTemas.Height + " pnlCor=" + pnlCor.Height);

        Verificar("dimensoes-secao-atualizacao",
            grpAtual.Height >= 150 && grpAtual.Bottom <= form.ClientSize.Height,
            "grpAtual=" + grpAtual.Height + " bottom=" + grpAtual.Bottom);

        string esperado = "";
        try
        {
            var cfg = InstituicaoConfiguracaoStore.Carregar();
            if (cfg != null)
                esperado = cfg.Nome ?? "";
        }
        catch { }
        Verificar("binding-nome-carregado",
            txtNome.Text == esperado,
            "txtNome='" + txtNome.Text + "' esperado='" + esperado + "'");
    }

    static void TestarTemaAplicado()
    {
        var primaria = Color.FromArgb(31, 72, 126);
        var btnSalvar = Campo<Button>("btnSalvar");
        btnSalvar.Enabled = true;
        var lblNome = Campo<Label>("lblNome");
        ThemeManager.Apply(form, primaria);
        Application.DoEvents();

        var btnCancelarDownload = Campo<CustomButton>("btnCancelarDownload");
        var btnVerificar = Campo<CustomButton>("btnVerificar");

        Verificar("tema-labels",
            lblNome.ForeColor == ThemeManager.GetLabelColor(primaria),
            "lblNome deve receber a cor de texto do tema");

        Verificar("tema-botao-primario",
            btnSalvar.BackColor == primaria && Campo<CustomButton>("btnApagarDados").BaseColor == primaria,
            "Salvar e Resetar devem acompanhar a cor primaria");

        // O ThemeManager trata CustomButton sempre com a cor primaria (sem a
        // regra "secundario por nome" que vale para Button padrao).
        Verificar("tema-custombutton",
            btnVerificar.BaseColor == primaria &&
            btnCancelarDownload.BaseColor == primaria,
            "CustomButtons (btnVerificar/btnCancelarDownload) devem receber a cor primaria");
    }

    static void TestarHelpers()
    {
        var t = typeof(ConfiguracaoForm);
        var truncar = t.GetMethod("TruncarNotas", BindingFlags.NonPublic | BindingFlags.Static);
        var percentual = t.GetMethod("CalcularPercentual", BindingFlags.NonPublic | BindingFlags.Static);
        var mensagem = t.GetMethod("MontarMensagemVersaoNova", BindingFlags.NonPublic | BindingFlags.Static);

        Verificar("helpers-existem", truncar != null && percentual != null && mensagem != null,
            "TruncarNotas/CalcularPercentual/MontarMensagemVersaoNova devem existir");

        string r1 = (string)truncar.Invoke(null, new object[] { null });
        string r2 = (string)truncar.Invoke(null, new object[] { "abc" });
        string longa = new string('x', 5000);
        string r3 = (string)truncar.Invoke(null, new object[] { longa });
        Verificar("truncar-notas",
            r1 == "" && r2 == "abc" && r3.Length >= 4000 && r3.Length < 4200 && r3.Contains("[notas truncadas]"),
            "TruncarNotas: null->vazio, curto->igual, longo->4000 + marcador");

        int p0 = (int)percentual.Invoke(null, new object[] { 0L, 0L });
        int p1 = (int)percentual.Invoke(null, new object[] { 50L, 100L });
        int p2 = (int)percentual.Invoke(null, new object[] { 150L, 100L });
        Verificar("calcular-percentual", p0 == 0 && p1 == 50 && p2 == 100,
            "CalcularPercentual: 0/0->0, 50/100->50, 150/100->100");

        var resultado = new ResultadoVerificacaoAtualizacao
        {
            Manifesto = new AtualizacaoManifesto { Versao = "9.9.9", Data = "20/10/2026" }
        };
        string msg = (string)mensagem.Invoke(null, new object[] { resultado });
        Verificar("mensagem-versao-nova",
            msg.Contains("9.9.9") && msg.Contains("20/10/2026"),
            "MontarMensagemVersaoNova deve citar versao e data");
    }

    static void TestarRepositorioDeAtualizacao()
    {
        var aceitar = typeof(AtualizacaoService).GetMethod("UrlPacoteAceitavel",
            BindingFlags.NonPublic | BindingFlags.Static);
        string[] permitidas = {
            "https://github.com/LouasDev/SistemaBiblioteca/releases/download/v1.0.2/SUB-Atualizacao-1.0.2.zip",
            "https://release-assets.githubusercontent.com/pacote.zip"
        };
        foreach (string url in permitidas)
            Verificar("host-pacote-permitido", (bool)aceitar.Invoke(null, new object[] { new Uri(url) }), url);

        var loopback = new Uri("http://127.0.0.1:8080/pacote.zip");
        Verificar("loopback-bloqueado-por-padrao", !(bool)aceitar.Invoke(null, new object[] { loopback }), loopback.ToString());
        var flagLoopback = typeof(AtualizacaoService).GetField("PermitirLoopbackParaTestes",
            BindingFlags.NonPublic | BindingFlags.Static);
        flagLoopback.SetValue(null, true);
        try
        {
            Verificar("loopback-permitido-em-teste", (bool)aceitar.Invoke(null, new object[] { loopback }), loopback.ToString());
        }
        finally
        {
            flagLoopback.SetValue(null, false);
        }

        string[] bloqueadas = {
            "https://github.com/LouasDev/SUB-Releases/releases/download/v1/pacote.zip",
            "https://github.com/outra-pessoa/SistemaBiblioteca/releases/download/v1/pacote.zip",
            "https://github.com/LouasDev/SistemaBiblioteca-outra/releases/download/v1/pacote.zip",
            "http://github.com/LouasDev/SistemaBiblioteca/releases/download/v1/pacote.zip",
            "https://example.com/pacote.zip"
        };
        foreach (string url in bloqueadas)
            Verificar("host-pacote-bloqueado", !(bool)aceitar.Invoke(null, new object[] { new Uri(url) }), url);

        var configuracao = new System.Xml.XmlDocument();
        configuracao.Load(Path.Combine(dirBin, "SUB.exe.config"));
        var manifesto = configuracao.SelectSingleNode(
            "/configuration/appSettings/add[@key='ManifestoAtualizacaoUrl']/@value");
        Verificar("manifesto-no-repositorio-do-projeto",
            manifesto != null && manifesto.Value ==
                "https://github.com/LouasDev/SistemaBiblioteca/releases/latest/download/version.json",
            "a distribuicao deve consultar as releases do SistemaBiblioteca");
    }

    static string LerChavePrivada()
    {
        try
        {
            string caminho = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".sub-releases", "chave-privada.xml");
            if (!File.Exists(caminho))
                return null;
            return File.ReadAllText(caminho);
        }
        catch
        {
            return null;
        }
    }

    static string MontarJsonManifesto(string versao, string notas)
    {
        return "{\"versao\":\"" + versao + "\",\"data\":\"20/10/2026\"," +
               "\"url\":\"http://127.0.0.1:1/pacote.zip\"," +
               "\"sha256\":\"" + new string('a', 64) + "\",\"tamanho\":1234," +
               "\"notas\":" + EscaparJson(notas) + "}";
    }

    static string EscaparJson(string valor)
    {
        return "\"" + valor.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    static byte[] Assinar(byte[] dados, string xmlChavePrivada)
    {
        using (var rsa = new RSACryptoServiceProvider())
        {
            rsa.FromXmlString(xmlChavePrivada);
            return rsa.SignData(dados, "SHA256");
        }
    }

    static int PortaLivre()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int porta = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return porta;
    }

    class Servidor : IDisposable
    {
        TcpListener listener;
        Thread thread;
        volatile bool rodando = true;
        public byte[] Corpo;
        public byte[] Assinatura;
        public int StatusCode = 200;

        public Servidor(int porta)
        {
            listener = new TcpListener(IPAddress.Loopback, porta);
            listener.Start();
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Start();
        }

        void Loop()
        {
            while (rodando)
            {
                TcpClient cliente = null;
                try { cliente = listener.AcceptTcpClient(); }
                catch { break; }
                using (cliente)
                {
                    try
                    {
                        cliente.ReceiveTimeout = 5000;
                        using (var stream = cliente.GetStream())
                        using (var reader = new StreamReader(stream, Encoding.ASCII))
                        {
                            string pedido = reader.ReadLine() ?? "";
                            while (!string.IsNullOrEmpty(reader.ReadLine())) { }
                            bool sig = pedido.Contains(".sig ");
                            byte[] dados = StatusCode == 200
                                ? (sig ? Assinatura : Corpo) : new byte[0];
                            string cabecalho = "HTTP/1.1 " + StatusCode + " Test\r\n" +
                                "Content-Length: " + dados.Length + "\r\nConnection: close\r\n\r\n";
                            byte[] bytes = Encoding.ASCII.GetBytes(cabecalho);
                            stream.Write(bytes, 0, bytes.Length);
                            stream.Write(dados, 0, dados.Length);
                        }
                    }
                    catch { }
                }
            }
        }

        public void Dispose()
        {
            rodando = false;
            try { listener.Stop(); } catch { }
        }
    }

    static void InvocarVerificar()
    {
        string antes = Campo<Label>("lblStatusAtualizacao").Text;
        Campo<Button>("btnVerificar").PerformClick();
        Verificar("clique-dispara-verificacao",
            !Campo<Button>("btnVerificar").Enabled ||
            Campo<Label>("lblStatusAtualizacao").Text != antes,
            "o botao visivel deve iniciar a verificacao e atualizar o status");
    }

    static string SemAcento(string valor)
    {
        if (valor == null)
            return "";
        var sb = new StringBuilder();
        foreach (char c in valor.Normalize(NormalizationForm.FormD))
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) !=
                System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    static void AguardarVerificacaoConcluir(int timeoutMs)
    {
        // O finally do handler reabilita o botao ao concluir, mesmo se duas
        // consultas consecutivas retornarem a mesma mensagem.
        var lbl = Campo<Label>("lblStatusAtualizacao");
        var pb = Campo<ProgressBar>("pbVerificando");
        var inicio = DateTime.Now;
        while (true)
        {
            Application.DoEvents();
            bool terminou = Campo<Button>("btnVerificar").Enabled && !pb.Visible;
            if (terminou)
                break;
            if ((DateTime.Now - inicio).TotalMilliseconds >= timeoutMs)
                throw new Exception("verificacao nao concluiu no tempo limite; status='" + lbl.Text + "'");
            Thread.Sleep(50);
        }
        Application.DoEvents();
    }

    static void TestarVerificarVersaoNova(string chave)
    {
        int porta = PortaLivre();
        string json = MontarJsonManifesto("99.0.0", "correcao de bugs - nota de teste");
        byte[] corpo = Encoding.UTF8.GetBytes(json);

        using (var servidor = new Servidor(porta))
        {
            servidor.Corpo = corpo;
            servidor.Assinatura = Encoding.ASCII.GetBytes(Convert.ToBase64String(Assinar(corpo, chave)));

            string url = "http://127.0.0.1:" + porta + "/version.json";
            ConfigurarUrl(url);
            InvocarVerificar();
            AguardarVerificacaoConcluir(40000);

            var lbl = Campo<Label>("lblStatusAtualizacao");
            var btnAtualizar = Campo<Button>("btnAtualizar");
            var btnNovidades = Campo<Button>("btnNovidades");
            var manifesto = Campo<AtualizacaoManifesto>("manifestoDisponivel");

            Verificar("verificar-versao-nova",
                lbl.Text.Contains("99.0.0") && btnAtualizar.Visible &&
                btnNovidades.Enabled && Campo<AtualizacaoManifesto>("notasDisponiveis").Notas.Contains("correcao de bugs") && manifesto != null &&
                manifesto.Versao == "99.0.0",
                "status='" + lbl.Text + "' btnAtualizar.Visible=" + btnAtualizar.Visible);
        }
    }

    static void TestarVerificarVersaoAtual(string chave)
    {
        int porta = PortaLivre();
        string versaoAtual = AtualizacaoService.VersaoAtual();
        string json = MontarJsonManifesto(versaoAtual, "Notas da versao instalada");
        byte[] corpo = Encoding.UTF8.GetBytes(json);

        using (var servidor = new Servidor(porta))
        {
            servidor.Corpo = corpo;
            servidor.Assinatura = Encoding.ASCII.GetBytes(Convert.ToBase64String(Assinar(corpo, chave)));

            string url = "http://127.0.0.1:" + porta + "/version.json";
            ConfigurarUrl(url);
            InvocarVerificar();
            AguardarVerificacaoConcluir(40000);

            var lbl = Campo<Label>("lblStatusAtualizacao");
            var btnAtualizar = Campo<Button>("btnAtualizar");
            var btnNovidades = Campo<Button>("btnNovidades");

            Verificar("verificar-versao-ja-atual",
                lbl.Text.Contains("mais recente") && !btnAtualizar.Visible &&
                btnNovidades.Enabled && Campo<AtualizacaoManifesto>("notasDisponiveis").Notas == "Notas da versao instalada",
                "status='" + lbl.Text + "'");
        }
    }

    static void TestarVerificarAssinaturaInvalida()
    {
        int porta = PortaLivre();
        string json = MontarJsonManifesto("99.0.0", "x");
        byte[] corpo = Encoding.UTF8.GetBytes(json);

        using (var servidor = new Servidor(porta))
        {
            servidor.Corpo = corpo;
            servidor.Assinatura = Encoding.ASCII.GetBytes("assinatura-invalida");

            string url = "http://127.0.0.1:" + porta + "/version.json";
            ConfigurarUrl(url);
            InvocarVerificar();
            AguardarVerificacaoConcluir(40000);

            var lbl = Campo<Label>("lblStatusAtualizacao");
            var btnAtualizar = Campo<Button>("btnAtualizar");

            Verificar("verificar-assinatura-invalida",
                lbl.Text.ToLowerInvariant().Contains("assinatura") && !btnAtualizar.Visible,
                "status='" + lbl.Text + "'");
        }
    }

    static void TestarVerificarSemInternet()
    {
        int porta = PortaLivre(); // porta sem servidor: connection refused
        string url = "http://127.0.0.1:" + porta + "/version.json";
        ConfigurarUrl(url);
        InvocarVerificar();
        AguardarVerificacaoConcluir(40000);

        var lbl = Campo<Label>("lblStatusAtualizacao");
        var btnAtualizar = Campo<Button>("btnAtualizar");
        Verificar("verificar-sem-internet",
            lbl.Text.ToLowerInvariant().Contains("conex") && !btnAtualizar.Visible,
            "status='" + lbl.Text + "'");
    }

    static void TestarVerificar404Amigavel()
    {
        int porta = PortaLivre();
        using (var servidor = new Servidor(porta))
        {
            servidor.StatusCode = 404;

            string url = "http://127.0.0.1:" + porta + "/version.json";
            ConfigurarUrl(url);
            InvocarVerificar();
            AguardarVerificacaoConcluir(40000);

            var lbl = Campo<Label>("lblStatusAtualizacao");
            var btnAtualizar = Campo<Button>("btnAtualizar");
            Verificar("verificar-404-amigavel",
                lbl.Text.Contains("HTTP 404") && SemAcento(lbl.Text).Contains("versao publicada") &&
                !btnAtualizar.Visible,
                "status='" + lbl.Text + "'");
        }
    }

    static void ConfigurarUrl(string url)
    {
        var campo = typeof(AtualizacaoService).GetField("UrlManifestoOverrideParaTestes",
            BindingFlags.NonPublic | BindingFlags.Static);
        if (campo == null)
            throw new Exception("UrlManifestoOverrideParaTestes nao encontrado no AtualizacaoService");
        campo.SetValue(null, url);
    }
}
