using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SUB.Updater
{
    internal static class Program
    {
        private const string NomeMutex = "Local\\SUB-Updater";
        private const string NomeMutexBootstrap = "Local\\SUB-Updater-Bootstrap";
        private const string ChavePublicaAssinaturaXml = "<RSAKeyValue><Modulus>rIsNQJZZE86st3cXLiauT6kB8Mq9dRTbhHtUJBVC2ul2jFnJ9fX8jACaVXzsNh0FKBORM4KYJ8vldDhSyQJSH/cJM4aRTlJnKTOnuYoIVffzKm4MftA87q4RA1QMikAF9yi24F/KEzF9C1MWgUPWxJ6ePBQu+ein2Xo0eWsEiA3neFl8+HTyjTVIi2tISMzls3WY1YGHZBeIHAML9E2uBkovj88kYYiZWJrrlIEYBuGQlCw6+nsm+nIUd6qJq4Ko30c0dvexumuhCtm37pH1A2bIj4i9MBX6TnT+VC82kZE9sV9+go9AFxfcUD0wHJeRF9gfP1gs99dTkuKEvxT5uQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        private static string caminhoLog;
        private static bool semMensagens;

        [STAThread]
        private static int Main(string[] args)
        {
            var argumentos = LerArgs(args);
            if (argumentos != null)
            {
                caminhoLog = Path.Combine(argumentos["dados"], "update", "updater.log");
                semMensagens = argumentos.ContainsKey("sem-mensagens");
            }

            if (argumentos != null && !argumentos.ContainsKey("updater-protegido"))
                return IniciarCopiaProtegida(args, argumentos);

            return ExecutarComMutex(args);
        }

        private static int ExecutarComMutex(string[] args)
        {
            bool criado;
            using (var mutex = new Mutex(true, NomeMutex, out criado))
            {
                if (!criado)
                {
                    Avisar("Já existe uma atualização em andamento neste computador. Aguarde-a terminar.");
                    return 1;
                }

                try
                {
                    return Executar(args);
                }
                catch (Exception ex)
                {
                    Log("ERRO INESPERADO: " + ex);
                    Avisar("Falha inesperada ao aplicar a atualização.\n\n" + ex.Message);
                    return 10;
                }
            }
        }

        private static int IniciarCopiaProtegida(string[] args, Dictionary<string, string> argumentos)
        {
            string pastaBootstrap = null;
            try
            {
                using (var mutexBootstrap = new Mutex(false, NomeMutexBootstrap))
                {
                    if (!mutexBootstrap.WaitOne(TimeSpan.FromSeconds(15)))
                        throw new IOException("Outra preparação do atualizador ainda está em andamento.");

                    try
                    {
                        var raiz = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SUB", "Updater", "Bootstrap");
                        GarantirPastaProtegida(raiz);
                        foreach (var anterior in Directory.GetDirectories(raiz))
                        {
                            if (!PastaBootstrapEmUso(anterior))
                                TentarApagarDiretorio(anterior);
                        }

                        pastaBootstrap = Path.Combine(raiz, Guid.NewGuid().ToString("N"));
                        GarantirPastaProtegida(pastaBootstrap);
                        var origem = Assembly.GetExecutingAssembly().Location;
                        var destino = Path.Combine(pastaBootstrap, "SUB-UPDATER.exe");
                        File.Copy(origem, destino, false);
                        Log("Cópia protegida do atualizador criada em: " + destino);

                        var argumentosFilho = new List<string>(args)
                        {
                            "--updater-protegido",
                            "--pid-bootstrap",
                            Process.GetCurrentProcess().Id.ToString()
                        };
                        var info = new ProcessStartInfo
                        {
                            FileName = destino,
                            Arguments = MontarLinhaArgumentos(argumentosFilho),
                            WorkingDirectory = pastaBootstrap,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        if (Process.Start(info) == null)
                            throw new InvalidOperationException("O Windows não iniciou a cópia protegida do atualizador.");
                        return 0;
                    }
                    finally
                    {
                        mutexBootstrap.ReleaseMutex();
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Falha ao preparar a cópia protegida do atualizador: " + ex);
                if (!string.IsNullOrEmpty(pastaBootstrap))
                    TentarApagarDiretorio(pastaBootstrap);
                int pid;
                if (int.TryParse(argumentos["pid"], out pid))
                {
                    if (AguardarEncerramentoBootstrap(pid, 10000))
                        TentarReabrir(Path.Combine(argumentos["pasta"], "SUB.exe"));
                }
                Avisar("Não foi possível preparar o atualizador com segurança. Nenhum arquivo do programa foi alterado.\n\n" + ex.Message);
                return 10;
            }
        }

        private static void GarantirPastaProtegida(string pasta)
        {
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            var herdadas = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-18"), FileSystemRights.FullControl,
                herdadas, PropagationFlags.None, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-544"), FileSystemRights.FullControl,
                herdadas, PropagationFlags.None, AccessControlType.Allow));

            if (Directory.Exists(pasta))
                Directory.SetAccessControl(pasta, security);
            else
                Directory.CreateDirectory(pasta, security);
        }

        private static string MontarLinhaArgumentos(IEnumerable<string> argumentos)
        {
            var valores = new List<string>();
            foreach (var argumento in argumentos)
            {
                var sb = new StringBuilder("\"");
                var barrasInvertidas = 0;
                foreach (var caractere in argumento ?? string.Empty)
                {
                    if (caractere == '\\')
                    {
                        barrasInvertidas++;
                        continue;
                    }

                    if (caractere == '"')
                    {
                        sb.Append('\\', barrasInvertidas * 2 + 1).Append('"');
                        barrasInvertidas = 0;
                        continue;
                    }

                    sb.Append('\\', barrasInvertidas).Append(caractere);
                    barrasInvertidas = 0;
                }
                sb.Append('\\', barrasInvertidas * 2).Append('"');
                valores.Add(sb.ToString());
            }
            return string.Join(" ", valores);
        }

        private static bool AguardarEncerramentoBootstrap(int pid, int timeoutMilissegundos)
        {
            try
            {
                using (var processo = Process.GetProcessById(pid))
                    return processo.WaitForExit(timeoutMilissegundos);
            }
            catch (ArgumentException)
            {
                return true;
            }
            catch (InvalidOperationException)
            {
                return true;
            }
        }

        private static int Executar(string[] args)
        {
            var a = LerArgs(args);
            if (a == null || !SUB.Utils.VersaoAplicativo.FormatoValido(a["versao"]))
            {
                Avisar("Argumentos inválidos.\nUso: SUB-UPDATER.exe --pid <pid> --pasta <instalação> --pacote <zip> --versao <0.0.0> --dados <dados> --manifesto <json> --assinatura <sig>");
                return 2;
            }

            semMensagens = a.ContainsKey("sem-mensagens");
            caminhoLog = Path.Combine(a["dados"], "update", "updater.log");
            Directory.CreateDirectory(Path.GetDirectoryName(caminhoLog));
            Log("Atualizador em execução: " + Assembly.GetExecutingAssembly().Location);

            var erro = ValidarPasta(a["pasta"], "pasta de instalação") ??
                       ValidarPasta(a["dados"], "pasta de dados");
            if (erro != null)
            {
                Log(erro);
                Avisar(erro);
                return 2;
            }

            if (File.Exists(Path.Combine(a["pasta"], "sub.sdf")) ||
                File.Exists(Path.Combine(a["pasta"], "instituicao.json")))
            {
                erro = "A pasta de instalação contém arquivos de dados (sub.sdf/instituicao.json). Atualização abortada por segurança.";
                Log(erro);
                Avisar(erro);
                return 2;
            }

            if (!File.Exists(a["pacote"]))
            {
                erro = "O pacote de atualização não foi encontrado: " + a["pacote"];
                Log(erro);
                Avisar(erro);
                return 2;
            }

            int pid;
            if (!int.TryParse(a["pid"], out pid))
            {
                Log("PID inválido.");
                return 2;
            }

            int timeout = 60;
            int timeoutArg;
            if (a.ContainsKey("timeout") && int.TryParse(a["timeout"], out timeoutArg) && timeoutArg > 0)
                timeout = timeoutArg;

            var versao = a["versao"];
            Log("=== Atualização iniciada ===");
            Log("Alvo: " + versao + " | Pasta: " + a["pasta"] + " | Pacote: " + a["pacote"]);

            var resultadoEspera = EsperarProcesso(pid, timeout);
            if (resultadoEspera != 0)
                return resultadoEspera;

            int pidBootstrap;
            if (a.ContainsKey("pid-bootstrap") &&
                (!int.TryParse(a["pid-bootstrap"], out pidBootstrap) || !AguardarEncerramentoBootstrap(pidBootstrap, 10000)))
            {
                Log("A cópia inicial do atualizador não encerrou no prazo.");
                Avisar("O atualizador não conseguiu liberar o executável antigo para a troca. Nenhum arquivo do programa foi alterado.");
                TentarReabrir(Path.Combine(a["pasta"], "SUB.exe"));
                return 8;
            }

            var carimbo = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var stagingProtegido = CriarPastaProtegida(carimbo);
            var pacoteProtegido = Path.Combine(stagingProtegido, "pacote.zip");
            var manifestoProtegido = Path.Combine(stagingProtegido, "version.json");
            var assinaturaProtegida = Path.Combine(stagingProtegido, "version.json.sig");
            var staging = Path.Combine(stagingProtegido, "staging");
            var rollbackDir = Path.Combine(a["dados"], "update", "rollback-" + carimbo);

            try
            {
                File.Copy(a["pacote"], pacoteProtegido, false);
                File.Copy(a["manifesto"], manifestoProtegido, false);
                File.Copy(a["assinatura"], assinaturaProtegida, false);
                ValidarManifestoEHash(manifestoProtegido, assinaturaProtegida, pacoteProtegido, versao);
                ExtrairPacoteValidado(pacoteProtegido, staging);
            }
            catch (Exception ex)
            {
                Log("Pacote rejeitado: " + ex.Message);
                TentarApagarDiretorio(stagingProtegido);
                Avisar("O pacote de atualização é inválido ou inseguro.\n\n" + ex.Message + "\n\nNada foi alterado.");
                return 3;
            }

            var listaNova = LerListaArquivos(Path.Combine(staging, "arquivos.txt")) ??
                            ListarArquivosDoDiretorio(staging);
            var listaAntiga = LerListaArquivos(Path.Combine(a["pasta"], "arquivos.txt"));

            foreach (var rel in listaNova)
            {
                if (!File.Exists(Path.Combine(staging, rel)))
                {
                    Log("Lista do pacote inconsistente: falta " + rel);
                    TentarApagarDiretorio(staging);
                    TentarApagarDiretorio(stagingProtegido);
                    Avisar("O pacote de atualização está incompleto (arquivos.txt não confere).\n\nNada foi alterado.");
                    return 3;
                }
            }

            var resultadoTroca = AplicarTroca(staging, a["pasta"], listaNova, listaAntiga, rollbackDir);
            if (!resultadoTroca.Sucesso)
            {
                Log("FALHA NA TROCA: " + resultadoTroca.Erro);
                RestaurarRollback(rollbackDir, resultadoTroca, a["pasta"]);
                TentarApagarDiretorio(stagingProtegido);
                Log("Rollback de arquivos concluído. Cópias preservadas em: " + rollbackDir);
                Avisar("Falha ao aplicar a atualização.\n\n" + resultadoTroca.Erro +
                       "\n\nOs arquivos da versão anterior foram restaurados.");
                TentarReabrir(Path.Combine(a["pasta"], "SUB.exe"));
                return 5;
            }

            var exeNovo = Path.Combine(a["pasta"], "SUB.exe");
            if (!File.Exists(exeNovo) || !VersaoConfere(exeNovo, versao))
            {
                var detalhe = !File.Exists(exeNovo)
                    ? "o arquivo SUB.exe não existe após a troca"
                    : "a versão do SUB.exe não corresponde a " + versao;
                Log("VERIFICAÇÃO PÓS-TROCA FALHOU: " + detalhe);
                RestaurarRollback(rollbackDir, resultadoTroca, a["pasta"]);
                TentarApagarDiretorio(stagingProtegido);
                Log("Rollback de arquivos concluído. Cópias preservadas em: " + rollbackDir);
                Avisar("A atualização não passou na verificação final.\n\n" + detalhe +
                       "\n\nOs arquivos da versão anterior foram restaurados.");
                TentarReabrir(Path.Combine(a["pasta"], "SUB.exe"));
                return 6;
            }

            TentarApagarDiretorio(stagingProtegido);
            try { File.Delete(a["pacote"]); } catch (IOException) { Log("Não foi possível remover o pacote: " + a["pacote"]); }

            EscreverRestauracaoManual(rollbackDir, a["pasta"], a["dados"]);
            File.WriteAllText(Path.Combine(a["dados"], "update", "rollback-pendente.txt"), rollbackDir);

            Log("Atualização aplicada com sucesso. Rollback preservado em: " + rollbackDir);
            Log("A limpeza do rollback ocorrerá após o primeiro início bem-sucedido do SUB novo.");

            var erroReabr = TentarReabrir(exeNovo);
            if (erroReabr != null)
            {
                Log("Não foi possível reabrir o SUB: " + erroReabr);
                Avisar("Atualização concluída, mas não foi possível reabrir o SUB automaticamente.\n\nAbra-o manualmente.");
                return 7;
            }

            Log("SUB reaberto. Atualização finalizada.");
            return 0;
        }

        private static Dictionary<string, string> LerArgs(string[] args)
        {
            var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < args.Length; i++)
            {
                var chave = args[i];
                if (!chave.StartsWith("--", StringComparison.Ordinal))
                    return null;
                chave = chave.Substring(2);

                if (chave.Equals("sem-mensagens", StringComparison.OrdinalIgnoreCase))
                {
                    mapa["sem-mensagens"] = "1";
                    continue;
                }

                if (chave.Equals("updater-protegido", StringComparison.OrdinalIgnoreCase))
                {
                    mapa["updater-protegido"] = "1";
                    continue;
                }

                if (i + 1 >= args.Length)
                    return null;
                mapa[chave] = args[++i];
            }

            var obrigatorios = new[] { "pid", "pasta", "pacote", "versao", "dados", "manifesto", "assinatura" };
            foreach (var obr in obrigatorios)
            {
                if (!mapa.ContainsKey(obr) || string.IsNullOrWhiteSpace(mapa[obr]))
                    return null;
            }

            return mapa;
        }

        private static string CriarPastaProtegida(string carimbo)
        {
            var raiz = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SUB", "Updater");
            Directory.CreateDirectory(raiz);
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-18"), FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-544"), FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            var dir = Path.Combine(raiz, Guid.NewGuid().ToString("N") + "-" + carimbo);
            Directory.CreateDirectory(dir, security);
            return dir;
        }

        private static void ValidarManifestoEHash(string caminhoManifesto, string caminhoAssinatura, string caminhoZip, string versaoEsperada)
        {
            var bytes = File.ReadAllBytes(caminhoManifesto);
            var assinaturaTexto = File.ReadAllText(caminhoAssinatura).Trim();
            byte[] assinatura;
            try { assinatura = Convert.FromBase64String(assinaturaTexto); }
            catch (FormatException) { throw new InvalidDataException("assinatura do manifesto malformada"); }

            using (var rsa = RSA.Create())
            {
                rsa.FromXmlString(ChavePublicaAssinaturaXml);
                if (!rsa.VerifyData(bytes, assinatura, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    throw new InvalidDataException("assinatura do manifesto inválida");
            }

            var json = new UTF8Encoding(false, true).GetString(RemoverBom(bytes));
            var dados = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (dados == null)
                throw new InvalidDataException("manifesto inválido");
            var versao = ValorTexto(dados, "versao");
            var sha256 = ValorTexto(dados, "sha256");
            object tamanhoObj;
            long tamanho;
            if (!dados.TryGetValue("tamanho", out tamanhoObj) || !long.TryParse(Convert.ToString(tamanhoObj), out tamanho))
                throw new InvalidDataException("tamanho inválido no manifesto");
            if (!string.Equals(versao, versaoEsperada, StringComparison.Ordinal) || !SUB.Utils.VersaoAplicativo.FormatoValido(versao))
                throw new InvalidDataException("versão do manifesto não corresponde à atualização solicitada");
            if (!Regex.IsMatch(sha256 ?? string.Empty, "\\A[0-9a-fA-F]{64}\\z"))
                throw new InvalidDataException("hash SHA-256 inválido no manifesto");
            var info = new FileInfo(caminhoZip);
            if (info.Length != tamanho)
                throw new InvalidDataException("tamanho da cópia protegida não confere com o manifesto");
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(caminhoZip, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var hash = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", string.Empty);
                if (!string.Equals(hash, sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("hash SHA-256 da cópia protegida não confere com a assinatura");
            }
        }

        private static string ValorTexto(Dictionary<string, object> dados, string chave)
        {
            object valor;
            return dados.TryGetValue(chave, out valor) ? Convert.ToString(valor) : null;
        }

        private static byte[] RemoverBom(byte[] bytes)
        {
            if (bytes != null && bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                var semBom = new byte[bytes.Length - 3];
                Buffer.BlockCopy(bytes, 3, semBom, 0, semBom.Length);
                return semBom;
            }
            return bytes ?? new byte[0];
        }

        private static string ValidarPasta(string pasta, string rotulo)
        {
            try
            {
                var full = Path.GetFullPath(pasta);
                if (string.Equals(full, Path.GetPathRoot(full), StringComparison.OrdinalIgnoreCase))
                    return "Raiz de disco não é aceita como " + rotulo + ": " + pasta;
                if (!Directory.Exists(full))
                    return "Pasta não encontrada (" + rotulo + "): " + pasta;
                return null;
            }
            catch (Exception)
            {
                return "Caminho inválido (" + rotulo + "): " + pasta;
            }
        }

        private static int EsperarProcesso(int pid, int timeoutSegundos)
        {
            Process proc;
            try
            {
                proc = Process.GetProcessById(pid);
            }
            catch (ArgumentException)
            {
                Log("O SUB (PID " + pid + ") já havia encerrado.");
                return 0;
            }

            using (proc)
            {
                Log("Aguardando o SUB (PID " + pid + ") encerrar (até " + timeoutSegundos + "s)...");
                if (proc.WaitForExit(timeoutSegundos * 1000))
                {
                    Log("O SUB encerrou normalmente.");
                    return 0;
                }

                Log("Timeout: o SUB ainda está em execução.");
                Avisar("O SUB ainda não foi fechado.\n\nFeche o aplicativo e execute a atualização novamente.\n(O processo não será encerrado automaticamente.)");
                return 4;
            }
        }

        private class EntradaZip
        {
            public string CaminhoRel;
            public ZipArchiveEntry Entry;
        }

        private static void ExtrairPacoteValidado(string caminhoZip, string staging)
        {
            var entradas = new List<EntradaZip>();

            using (var zip = ZipFile.OpenRead(caminhoZip))
            {
                foreach (var entry in zip.Entries)
                {
                    var nome = entry.FullName;
                    if (string.IsNullOrEmpty(nome))
                        continue;

                    if (nome.IndexOf(':') >= 0)
                        throw new InvalidDataException("entrada com caminho inválido (ADS): " + nome);

                    if (nome.StartsWith("/", StringComparison.Ordinal) ||
                        nome.StartsWith("\\", StringComparison.Ordinal) ||
                        (nome.Length >= 2 && nome[1] == ':'))
                        throw new InvalidDataException("caminho absoluto não é aceito: " + nome);

                    var partes = nome.Replace('\\', '/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                    var ehDiretorio = nome.EndsWith("/", StringComparison.Ordinal) || nome.EndsWith("\\", StringComparison.Ordinal);

                    foreach (var parte in partes)
                    {
                        if (parte == "." || parte == "..")
                            throw new InvalidDataException("entrada com caminho relativo ('..'): " + nome);
                        if (parte != parte.TrimEnd(' ', '.'))
                            throw new InvalidDataException("nome com ponto ou espaço final: " + nome);
                    }

                    if (EhProtegido(partes))
                        throw new InvalidDataException("o pacote contém arquivo de dados protegido: " + nome);

                    if (!ehDiretorio)
                    {
                        entradas.Add(new EntradaZip
                        {
                            CaminhoRel = string.Join(Path.DirectorySeparatorChar.ToString(), partes),
                            Entry = entry
                        });
                    }
                }

                if (entradas.Count == 0)
                    throw new InvalidDataException("o pacote está vazio");

                var stagingFull = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
                Directory.CreateDirectory(staging);

                foreach (var entrada in entradas)
                {
                    var destino = Path.GetFullPath(Path.Combine(staging, entrada.CaminhoRel));
                    if (!destino.StartsWith(stagingFull, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("entrada escapa da pasta de destino: " + entrada.Entry.FullName);

                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    entrada.Entry.ExtractToFile(destino, true);
                }
            }
        }

        private static bool EhProtegido(string[] partes)
        {
            if (partes == null || partes.Length == 0)
                return false;

            var ultimo = NormalizarNome(partes[partes.Length - 1]);
            if (ultimo.StartsWith("sub.sdf", StringComparison.Ordinal))
                return true;
            if (ultimo.StartsWith("instituicao.json", StringComparison.Ordinal))
                return true;

            foreach (var parte in partes)
            {
                var n = NormalizarNome(parte);
                if (n == "mapeamentoanual" || n == "relatorios" || n == "backups" || n == "update")
                    return true;
            }

            return false;
        }

        private static string NormalizarNome(string valor)
        {
            return (valor ?? string.Empty).Trim().TrimEnd('.', ' ').ToLowerInvariant();
        }

        private static List<string> LerListaArquivos(string caminho)
        {
            if (!File.Exists(caminho))
                return null;

            var lista = new List<string>();
            foreach (var linha in File.ReadAllLines(caminho))
            {
                var t = linha.Trim();
                if (t.Length == 0 || t.StartsWith("#", StringComparison.Ordinal))
                    continue;

                var rel = t.Replace('/', Path.DirectorySeparatorChar)
                           .Replace('\\', Path.DirectorySeparatorChar);

                if (EhCaminhoRelInseguro(rel))
                {
                    Log("Ignorando linha insegura em " + Path.GetFileName(caminho) + ": " + t);
                    continue;
                }

                lista.Add(rel);
            }

            return lista;
        }

        private static bool EhCaminhoRelInseguro(string rel)
        {
            if (string.IsNullOrWhiteSpace(rel))
                return true;
            if (Path.IsPathRooted(rel) || rel.IndexOf(':') >= 0)
                return true;

            var partes = rel.Split(new[] { Path.DirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var parte in partes)
            {
                if (parte == "." || parte == "..")
                    return true;
                if (parte != parte.TrimEnd(' ', '.'))
                    return true;
            }

            return EhProtegido(partes);
        }

        private static List<string> ListarArquivosDoDiretorio(string raiz)
        {
            var raizFull = Path.GetFullPath(raiz);
            var lista = new List<string>();
            foreach (var arquivo in Directory.GetFiles(raizFull, "*", SearchOption.AllDirectories))
            {
                lista.Add(arquivo.Substring(raizFull.Length + 1));
            }
            return lista;
        }

        private class ResultadoTroca
        {
            public bool Sucesso;
            public string Erro;
            public readonly List<string> Substituidos = new List<string>();
            public readonly List<string> Adicionados = new List<string>();
            public readonly List<string> Removidos = new List<string>();
        }

        private static ResultadoTroca AplicarTroca(string staging, string pasta, List<string> listaNova, List<string> listaAntiga, string rollbackDir)
        {
            var res = new ResultadoTroca();
            Directory.CreateDirectory(rollbackDir);

            var setNova = new HashSet<string>(listaNova, StringComparer.OrdinalIgnoreCase);
            HashSet<string> setAntiga = null;
            if (listaAntiga != null)
                setAntiga = new HashSet<string>(listaAntiga, StringComparer.OrdinalIgnoreCase);

            foreach (var rel in listaNova)
            {
                try
                {
                    var src = Path.Combine(staging, rel);
                    var dst = Path.Combine(pasta, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));

                    if (File.Exists(dst))
                    {
                        var rb = Path.Combine(rollbackDir, rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(rb));
                        File.Copy(dst, rb, true);
                        res.Substituidos.Add(rel);
                    }
                    else
                    {
                        res.Adicionados.Add(rel);
                    }

                    File.Copy(src, dst, true);
                    Log("Aplicado: " + rel);
                }
                catch (Exception ex)
                {
                    res.Erro = "Falha ao aplicar '" + rel + "': " + ex.Message;
                    return res;
                }
            }

            if (setAntiga != null)
            {
                foreach (var rel in setAntiga)
                {
                    if (setNova.Contains(rel))
                        continue;

                    try
                    {
                        var dst = Path.Combine(pasta, rel);
                        if (File.Exists(dst))
                        {
                            var rb = Path.Combine(rollbackDir, rel);
                            Directory.CreateDirectory(Path.GetDirectoryName(rb));
                            File.Copy(dst, rb, true);
                            File.Delete(dst);
                            res.Removidos.Add(rel);
                            Log("Removido (obsoleto): " + rel);
                        }
                    }
                    catch (Exception ex)
                    {
                        res.Erro = "Falha ao remover obsoleto '" + rel + "': " + ex.Message;
                        return res;
                    }
                }
            }

            res.Sucesso = true;
            return res;
        }

        private static void RestaurarRollback(string rollbackDir, ResultadoTroca res, string pasta)
        {
            foreach (var rel in res.Adicionados)
            {
                try
                {
                    var dst = Path.Combine(pasta, rel);
                    if (File.Exists(dst))
                        File.Delete(dst);
                }
                catch (Exception ex) { Log("Rollback (remoção de novo): falha em " + rel + ": " + ex.Message); }
            }

            foreach (var rel in res.Substituidos)
            {
                RestaurarUm(rollbackDir, rel, pasta);
            }

            foreach (var rel in res.Removidos)
            {
                RestaurarUm(rollbackDir, rel, pasta);
            }
        }

        private static void RestaurarUm(string rollbackDir, string rel, string pasta)
        {
            try
            {
                var origem = Path.Combine(rollbackDir, rel);
                if (File.Exists(origem))
                {
                    var dst = Path.Combine(pasta, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(origem, dst, true);
                    Log("Restaurado: " + rel);
                }
            }
            catch (Exception ex) { Log("Rollback: falha ao restaurar " + rel + ": " + ex.Message); }
        }

        private static void EscreverRestauracaoManual(string rollbackDir, string pasta, string dados)
        {
            var texto = new StringBuilder();
            texto.AppendLine("RESTAURAÇÃO MANUAL DA VERSÃO ANTERIOR");
            texto.AppendLine("Gerado em: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
            texto.AppendLine();
            texto.AppendLine("1. Feche o SUB (se estiver aberto).");
            texto.AppendLine("2. Copie TODO o conteúdo abaixo de volta para a pasta do programa:");
            texto.AppendLine("   " + rollbackDir);
            texto.AppendLine("   Pasta do programa: " + pasta);
            texto.AppendLine("3. (Se o banco tiver sido afetado) substitua os arquivos em:");
            texto.AppendLine("   " + Path.Combine(dados, "SUB") + " (sub.sdf)");
            texto.AppendLine("   " + dados + " (instituicao.json)");
            texto.AppendLine("   pelos arquivos do backup mais recente em:");
            texto.AppendLine("   " + Path.Combine(dados, "backups"));
            texto.AppendLine("4. Abra o SUB novamente.");
            texto.AppendLine();
            texto.AppendLine("OBS: este diretório de rollback só é apagado automaticamente");
            texto.AppendLine("após o SUB iniciar com sucesso uma vez.");

            File.WriteAllText(Path.Combine(rollbackDir, "RESTAURACAO.txt"), texto.ToString());
        }

        private static string TentarReabrir(string exe)
        {
            try
            {
                var inicio = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                    Arguments = "\"" + exe + "\"",
                    UseShellExecute = true
                };
                Process.Start(inicio);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        private static bool VersaoConfere(string exe, string esperada)
        {
            var atual = FileVersionInfo.GetVersionInfo(exe).FileVersion;
            return SUB.Utils.VersaoAplicativo.Formatar(atual) != null &&
                   SUB.Utils.VersaoAplicativo.FormatoValido(esperada) &&
                   CompararVersoes(atual, esperada) == 0;
        }

        private static int CompararVersoes(string a, string b)
        {
            return SUB.Utils.VersaoAplicativo.Comparar(a, b);
        }

        private static void TentarApagarDiretorio(string pasta)
        {
            try
            {
                if (Directory.Exists(pasta))
                    Directory.Delete(pasta, true);
            }
            catch (Exception ex) { Log("Não foi possível remover " + pasta + ": " + ex.Message); }
        }

        private static bool PastaBootstrapEmUso(string pasta)
        {
            string prefixo;
            try
            {
                prefixo = Path.GetFullPath(pasta).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            }
            catch (Exception)
            {
                return true;
            }

            Process[] processos;
            try
            {
                processos = Process.GetProcessesByName("SUB-UPDATER");
            }
            catch (Exception)
            {
                return true;
            }

            bool verificacaoInconclusiva = false;
            foreach (var processo in processos)
            {
                using (processo)
                {
                    try
                    {
                        var modulo = processo.MainModule;
                        if (modulo != null && modulo.FileName.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                    catch (Exception)
                    {
                        verificacaoInconclusiva = true;
                    }
                }
            }

            return verificacaoInconclusiva;
        }

        private static void Log(string mensagem)
        {
            try
            {
                if (string.IsNullOrEmpty(caminhoLog))
                    return;
                Directory.CreateDirectory(Path.GetDirectoryName(caminhoLog));
                File.AppendAllText(caminhoLog,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + mensagem + Environment.NewLine);
            }
            catch (IOException) { }
        }

        private static void Avisar(string mensagem)
        {
            if (semMensagens)
                return;
            try
            {
                MessageBox.Show(mensagem, "Atualização do SUB", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception) { }
        }
    }
}
