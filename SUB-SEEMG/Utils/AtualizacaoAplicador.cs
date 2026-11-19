using System;
using System.Diagnostics;
using System.IO;
using System.ComponentModel;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows.Forms;
using SUB.Models;

namespace SUB.Utils
{
    public static class AtualizacaoAplicador
    {
        public static string PastaInstalacao => Application.StartupPath;
        public static string CaminhoUpdaterInstalado => Path.Combine(Application.StartupPath, "SUB-UPDATER.exe");

        public static string ValidarPacoteParaAplicar(string caminhoZip, AtualizacaoManifesto manifesto)
        {
            if (manifesto == null)
                return "Manifesto de atualização indisponível.";
            if (string.IsNullOrWhiteSpace(caminhoZip) || !File.Exists(caminhoZip))
                return "O pacote baixado não foi encontrado. Verifique novamente as atualizações.";
            var info = new FileInfo(caminhoZip);
            if (info.Length != manifesto.Tamanho)
                return "O tamanho do pacote não confere mais com o manifesto. Baixe novamente.";
            var hash = AtualizacaoService.CalcularSha256(caminhoZip);
            if (!string.Equals(hash, (manifesto.Sha256 ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
                return "O hash SHA-256 do pacote não confere mais. Baixe novamente.";
            if (!File.Exists(CaminhoUpdaterInstalado))
                return "O atualizador (SUB-UPDATER.exe) não foi encontrado na pasta do programa.";
            return null;
        }

        public static string FazerBackupDados()
        {
            return FazerBackupDados(AppPaths.AppDataFolder);
        }

        internal static string FazerBackupDados(string dadosFolder)
        {
            try
            {
                var carimbo = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                var destino = Path.Combine(dadosFolder, "backups", carimbo);
                Directory.CreateDirectory(destino);
                var pastaBanco = Path.Combine(dadosFolder, "SUB");
                if (Directory.Exists(pastaBanco))
                {
                    foreach (var arquivo in Directory.GetFiles(pastaBanco, "sub.sdf*"))
                        File.Copy(arquivo, Path.Combine(destino, Path.GetFileName(arquivo)), true);
                }

                var config = Path.Combine(dadosFolder, "instituicao.json");
                if (File.Exists(config))
                    File.Copy(config, Path.Combine(destino, "instituicao.json"), true);
                PodarBackups(Path.Combine(dadosFolder, "backups"), 3);
                return null;
            }
            catch (Exception ex)
            {
                return "Falha ao fazer o backup dos dados: " + ex.Message;
            }
        }

        internal static void PodarBackups(string pastaBackups, int manter)
        {
            if (!Directory.Exists(pastaBackups))
                return;
            var pastas = Directory.GetDirectories(pastaBackups);
            Array.Sort(pastas, StringComparer.Ordinal);
            for (int i = 0; i < pastas.Length - manter; i++)
                Directory.Delete(pastas[i], true);
        }

        public static string IniciarUpdater(AtualizacaoManifesto manifesto, string caminhoZip, byte[] bytesManifesto, byte[] bytesAssinatura)
        {
            var manifestoLocal = Path.Combine(AppPaths.UpdateFolder, "manifesto-aplicar.json");
            var assinaturaLocal = Path.Combine(AppPaths.UpdateFolder, "manifesto-aplicar.json.sig");
            try
            {
                if (bytesManifesto == null || bytesAssinatura == null)
                    return "Não foi possível recuperar a assinatura validada da atualização. Verifique novamente as atualizações.";
                Directory.CreateDirectory(AppPaths.UpdateFolder);
                GarantirAcessoTemporarioAoAtualizador(AppPaths.UpdateFolder);
                File.WriteAllBytes(manifestoLocal, bytesManifesto);
                File.WriteAllBytes(assinaturaLocal, bytesAssinatura);
                var info = new ProcessStartInfo
                {
                    FileName = CaminhoUpdaterInstalado,
                    Arguments = string.Format("--pid {0} --pasta \"{1}\" --pacote \"{2}\" --versao \"{3}\" --dados \"{4}\" --manifesto \"{5}\" --assinatura \"{6}\"",
                        Process.GetCurrentProcess().Id, PastaInstalacao, caminhoZip, AtualizacaoService.NormalizarVersao(manifesto.Versao), AppPaths.AppDataFolder, manifestoLocal, assinaturaLocal),
                    UseShellExecute = true,
                    Verb = "runas",
                    WorkingDirectory = PastaInstalacao
                };
                Process.Start(info);
                return null;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                ApagarMetadadosTemporarios(manifestoLocal, assinaturaLocal);
                return "A atualização foi cancelada na confirmação do Windows. Nada foi aplicado.";
            }
            catch (Exception ex)
            {
                ApagarMetadadosTemporarios(manifestoLocal, assinaturaLocal);
                return "Falha ao iniciar o atualizador: " + ex.Message;
            }
        }

        private static void ApagarMetadadosTemporarios(string manifesto, string assinatura)
        {
            try { if (File.Exists(manifesto)) File.Delete(manifesto); } catch (IOException) { }
            try { if (File.Exists(assinatura)) File.Delete(assinatura); } catch (IOException) { }
        }

        private static void GarantirAcessoTemporarioAoAtualizador(string pasta)
        {
            var security = Directory.GetAccessControl(pasta);
            var herdadas = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-18"), FileSystemRights.FullControl,
                herdadas, PropagationFlags.None, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-544"), FileSystemRights.Modify,
                herdadas, PropagationFlags.None, AccessControlType.Allow));
            var usuario = WindowsIdentity.GetCurrent().User;
            if (usuario != null)
                security.AddAccessRule(new FileSystemAccessRule(usuario, FileSystemRights.FullControl,
                    herdadas, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(pasta, security);
        }

        public static void ConcluirAtualizacaoPendente()
        {
            ConcluirAtualizacaoPendente(AppPaths.UpdateFolder);
        }

        internal static void ConcluirAtualizacaoPendente(string pastaUpdate)
        {
            try
            {
                var pendente = Path.Combine(pastaUpdate, "rollback-pendente.txt");
                if (!File.Exists(pendente))
                    return;
                var rollback = (File.ReadAllText(pendente) ?? string.Empty).Trim();
                var rollbackFull = Path.GetFullPath(rollback);
                var baseFull = Path.GetFullPath(pastaUpdate) + Path.DirectorySeparatorChar;
                File.WriteAllText(Path.Combine(pastaUpdate, "atualizacao-ok.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " - versao " + AtualizacaoService.VersaoAtual());
                if (rollbackFull.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase) && Directory.Exists(rollbackFull))
                {
                    Directory.Delete(rollbackFull, true);
                }

                File.Delete(pendente);
            }
            catch
            {
            }
        }
    }
}
