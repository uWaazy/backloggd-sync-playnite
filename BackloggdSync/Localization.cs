using System;
using System.Collections.Generic;
using System.Globalization;

namespace BackloggdSync
{
    /// <summary>Textos do plugin. Uso: L.T("chave", args). Ordem de cada linha: pt-BR, en, es.</summary>
    public static class L
    {
        public const string Auto = "auto";

        private const int Pt = 0, En = 1, Es = 2;
        private static int _lang = En;

        public static void Configure(string preference, string playniteLanguage)
        {
            var wanted = (preference ?? Auto).Trim().ToLowerInvariant();
            if (wanted == Auto || wanted.Length == 0)
            {
                wanted = (playniteLanguage ?? "").Trim().ToLowerInvariant();
                if (wanted.Length == 0) wanted = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            }

            if (wanted.StartsWith("pt", StringComparison.Ordinal)) _lang = Pt;
            else if (wanted.StartsWith("es", StringComparison.Ordinal)) _lang = Es;
            else _lang = En;
        }

        public static string Pick(string[] row)
        {
            if (row == null || row.Length == 0) return "";
            return row[Math.Min(_lang, row.Length - 1)];
        }

        public static string T(string key, params object[] args)
        {
            string[] row;
            if (!Table.TryGetValue(key, out row)) return key;

            var text = row[_lang];
            if (args == null || args.Length == 0) return text;

            try { return string.Format(CultureInfo.CurrentCulture, text, args); }
            catch (FormatException) { return text; }
        }

        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            ["app.name"] = new[] { "Backloggd Sync", "Backloggd Sync", "Backloggd Sync" },
            ["sync.intro"] = new[]
            {
                "Envia o tempo jogado (por dia), o status e a nota dos seus jogos do Playnite para o seu diário no Backloggd. Não é oficial e não tem ligação com o Backloggd. Você entra no site pela janela do próprio Backloggd; o plugin nunca vê nem guarda a sua senha.",
                "Sends your Playnite playtime (per day), status and rating to your Backloggd journal. Unofficial and not affiliated with Backloggd. You sign in through Backloggd's own window; the plugin never sees or stores your password.",
                "Envía tu tiempo jugado (por día), estado y nota de Playnite a tu diario de Backloggd. No es oficial y no está afiliado a Backloggd. Inicias sesión en la propia ventana de Backloggd; el plugin nunca ve ni guarda tu contraseña."
            },
            ["status.none"] = new[] { "Não conectado ao Backloggd", "Not connected to Backloggd", "No conectado a Backloggd" },
            ["status.user"] = new[] { "Conectado como {0}", "Connected as {0}", "Conectado como {0}" },
            ["status.pending"] = new[] { "{0} envio(s) pendente(s)", "{0} pending item(s)", "{0} envío(s) pendiente(s)" },
            ["status.sending"] = new[] { "enviando...", "sending...", "enviando..." },
            ["status.sending.progress"] = new[] { "enviando {0}/{1} ({2}%)...", "sending {0}/{1} ({2}%)...", "enviando {0}/{1} ({2}%)..." },
            ["status.checking"] = new[] { "Verificando...", "Checking...", "Verificando..." },
            ["btn.login"] = new[] { "Entrar no Backloggd", "Sign in to Backloggd", "Iniciar sesión en Backloggd" },
            ["btn.check"] = new[] { "Verificar conexão", "Check connection", "Verificar conexión" },
            ["btn.sendnow"] = new[] { "Enviar pendências agora", "Send pending now", "Enviar pendientes ahora" },
            ["opt.auto"] = new[] { "Enviar automaticamente ao fechar um jogo", "Send automatically when a game closes", "Enviar automáticamente al cerrar un juego" },
            ["opt.time"] = new[] { "Enviar o tempo jogado (uma sessão por dia no diário)", "Send playtime (one session per day in the journal)", "Enviar el tiempo jugado (una sesión por día en el diario)" },
            ["opt.status"] = new[] { "Enviar o status (Jogado, Jogando, Backlog)", "Send status (Played, Playing, Backlog)", "Enviar el estado (Jugado, Jugando, Backlog)" },
            ["opt.master"] = new[] { "Marcar o troféu (Mastered) quando todas as conquistas estiverem desbloqueadas", "Set the trophy (Mastered) when all achievements are unlocked", "Marcar el trofeo (Mastered) cuando todos los logros estén desbloqueados" },
            ["opt.rating"] = new[] { "Enviar a nota (Avaliação do usuário do Playnite)", "Send rating (Playnite user score)", "Enviar la nota (puntuación de usuario de Playnite)" },
            ["opt.reviews"] = new[] { "Sincronizar reviews/comentários (Notas do Playnite ↔ Backloggd)", "Sync reviews/comments (Playnite Notes ↔ Backloggd)", "Sincronizar reseñas/comentarios (Notas de Playnite ↔ Backloggd)" },
            ["opt.note"] = new[]
            {
                "O tempo vai para um Log chamado \"Playnite\" no diário do jogo; seus outros Logs nunca são alterados. Cada envio é conferido relendo o site e, se algo falhar, fica na fila para nova tentativa.",
                "Time goes to a Log named \"Playnite\" in the game's journal; your other Logs are never changed. Each send is verified by reading the site back, and failures stay queued for retry.",
                "El tiempo va a un Log llamado \"Playnite\" en el diario del juego; tus otros Logs nunca se modifican. Cada envío se verifica releyendo el sitio y, si algo falla, queda en cola para reintentar."
            },
            ["notify.login"] = new[] { "Backloggd Sync: entre no Backloggd nas configurações do plugin para enviar as pendências.", "Backloggd Sync: sign in to Backloggd in the plugin settings to send pending items.", "Backloggd Sync: inicia sesión en Backloggd en los ajustes del plugin para enviar los pendientes." },
            ["notify.blocked"] = new[] { "Backloggd Sync: o site bloqueou ou limitou as requisições (proteção anti-robô). O envio foi pausado; tente de novo mais tarde.", "Backloggd Sync: the site blocked or rate-limited requests (anti-bot protection). Sending was paused; try again later.", "Backloggd Sync: el sitio bloqueó o limitó las solicitudes (protección anti-robot). El envío se pausó; inténtalo más tarde." },
            ["notify.stuck"] = new[] { "Backloggd Sync: o envio travou e foi cancelado. Tente de novo; se repetir, mande o extensions.log.", "Backloggd Sync: the send got stuck and was cancelled. Try again; if it repeats, send the extensions.log.", "Backloggd Sync: el envío se atascó y se canceló. Inténtalo de nuevo; si se repite, envía el extensions.log." },
            ["notify.unknownpage"] = new[] { "Backloggd Sync: não reconheci a página do Backloggd (você está deslogado ou o site mudou). Clique aqui para entrar de novo; se continuar, o site pode ter mudado.", "Backloggd Sync: I did not recognize the Backloggd page (you are signed out or the site changed). Click here to sign in again; if it keeps happening, the site may have changed.", "Backloggd Sync: no reconocí la página de Backloggd (sesión cerrada o el sitio cambió). Haz clic aquí para entrar de nuevo; si continúa, el sitio puede haber cambiado." },
            ["notify.site"] = new[] { "Backloggd Sync: os envios falharam 3 vezes seguidas mesmo com você conectado. O Backloggd pode ter mudado; veja se há uma versão nova do plugin ou abra uma issue com o extensions.log.", "Backloggd Sync: sends failed 3 times in a row even though you are signed in. Backloggd may have changed; check for a new plugin version or open an issue with the extensions.log.", "Backloggd Sync: los envíos fallaron 3 veces seguidas aunque estás conectado. Backloggd puede haber cambiado; revisa si hay una versión nueva del plugin o abre un issue con el extensions.log." },
            ["pend.header"] = new[] { "Pendências", "Pending items", "Pendientes" },
            ["pend.note"] = new[] { "O que está na fila e por que ainda não foi. Jogos sem vínculo podem ser vinculados aqui mesmo.", "What is in the queue and why it has not gone yet. Unlinked games can be linked right here.", "Lo que está en la cola y por qué aún no salió. Los juegos sin vínculo se pueden vincular aquí mismo." },
            ["pend.none"] = new[] { "Nada pendente.", "Nothing pending.", "Nada pendiente." },
            ["pend.more"] = new[] { "... e mais {0}.", "... and {0} more.", "... y {0} más." },
            ["pend.link"] = new[] { "Vincular...", "Link...", "Vincular..." },
            ["pend.discard"] = new[] { "Descartar", "Discard", "Descartar" },
            ["pend.statusonly"] = new[] { "status e nota", "status and rating", "estado y nota" },
            ["reason.needlink"] = new[] { "Aguardando vínculo: não achei o jogo no Backloggd com certeza.", "Waiting for a link: could not match the game on Backloggd with certainty.", "Esperando vínculo: no pude identificar el juego en Backloggd con certeza." },
            ["reason.error"] = new[] { "Erro na última tentativa: {0}", "Error on the last attempt: {0}", "Error en el último intento: {0}" },
            ["reason.login"] = new[] { "Você não está conectado ao Backloggd (use Entrar no Backloggd).", "You are not signed in to Backloggd (use Sign in to Backloggd).", "No estás conectado a Backloggd (usa Iniciar sesión en Backloggd)." },
            ["reason.blocked"] = new[] { "O site bloqueou ou limitou as requisições; tente mais tarde.", "The site blocked or rate-limited requests; try later.", "El sitio bloqueó o limitó las solicitudes; inténtalo más tarde." },
            ["reason.stuck"] = new[] { "O último envio travou e foi cancelado.", "The last send got stuck and was cancelled.", "El último envío se atascó y se canceló." },
            ["reason.site"] = new[] { "Falhas seguidas: o Backloggd pode ter mudado.", "Repeated failures: Backloggd may have changed.", "Fallos seguidos: Backloggd puede haber cambiado." },
            ["reason.waiting"] = new[] { "Na fila, aguardando o próximo envio.", "Queued, waiting for the next send.", "En cola, esperando el próximo envío." },
            ["link.other"] = new[] { "Nenhum desses: buscar com outro nome...", "None of these: search with another name...", "Ninguno: buscar con otro nombre..." },
            ["link.pick"] = new[] { "Qual versão é '{0}'?", "Which version is '{0}'?", "¿Qué versión es '{0}'?" },
            ["login.ok"] = new[] { "Login feito com sucesso! Conectado como {0}.", "Signed in successfully! Connected as {0}.", "¡Sesión iniciada con éxito! Conectado como {0}." },
            ["login.fail"] = new[] { "Não consegui confirmar o login no Backloggd. Tente de novo (Entrar no Backloggd).", "Could not confirm the Backloggd sign-in. Try again (Sign in to Backloggd).", "No pude confirmar el inicio de sesión en Backloggd. Inténtalo de nuevo (Iniciar sesión en Backloggd)." },
            ["notify.synced"] = new[] { "Backloggd Sync: {0} jogo(s) enviado(s).", "Backloggd Sync: {0} game(s) sent.", "Backloggd Sync: {0} juego(s) enviado(s)." },
            ["notify.needlink"] = new[] { "Backloggd Sync: não achei '{0}' com certeza. Clique com o botão direito no jogo > Backloggd Sync > Vincular jogo.", "Backloggd Sync: could not match '{0}' with certainty. Right-click the game > Backloggd Sync > Link game.", "Backloggd Sync: no pude identificar '{0}' con certeza. Clic derecho en el juego > Backloggd Sync > Vincular juego." },
            ["menu.link"] = new[] { "Vincular jogo do Backloggd...", "Link Backloggd game...", "Vincular juego de Backloggd..." },
            ["menu.syncstatus"] = new[] { "Enviar status e nota agora", "Send status and rating now", "Enviar estado y nota ahora" },
            ["menu.ignore"] = new[] { "Não enviar este jogo", "Do not send this game", "No enviar este juego" },
            ["menu.unignore"] = new[] { "Voltar a enviar este jogo", "Send this game again", "Volver a enviar este juego" },
            ["menu.sendpending"] = new[] { "Enviar pendências agora", "Send pending now", "Enviar pendientes ahora" },
            ["link.title"] = new[] { "Vincular ao Backloggd", "Link to Backloggd", "Vincular a Backloggd" },
            ["link.prompt"] = new[] { "Nome do jogo para buscar no Backloggd:", "Game name to search on Backloggd:", "Nombre del juego a buscar en Backloggd:" },
            ["link.searching"] = new[] { "Buscando no Backloggd...", "Searching Backloggd...", "Buscando en Backloggd..." },
            ["link.none"] = new[] { "Nenhum resultado (ou você não está conectado).", "No results (or you are not signed in).", "Sin resultados (o no has iniciado sesión)." },
            ["link.done"] = new[] { "'{0}' vinculado a '{1}'. Enviando os dados do jogo para o Backloggd...", "'{0}' linked to '{1}'. Sending the game's data to Backloggd...", "'{0}' vinculado a '{1}'. Enviando los datos del juego a Backloggd..." },
            ["window.err"] = new[] { "Não foi possível abrir a janela do site: {0}", "Could not open the site window: {0}", "No se pudo abrir la ventana del sitio: {0}" },
            ["btn.checkupdate"] = new[] { "Verificar atualizações", "Check for updates", "Buscar actualizaciones" },
            ["notify.update"] = new[] { "Nova versão do Backloggd Sync disponível: {0}. Clique para atualizar.", "New Backloggd Sync version available: {0}. Click to update.", "Nueva versión de Backloggd Sync disponible: {0}. Haz clic para actualizar." },
            ["update.confirm"] = new[] { "Deseja baixar e instalar a versão {0} do Backloggd Sync agora?", "Do you want to download and install Backloggd Sync {0} now?", "¿Deseas descargar e instalar Backloggd Sync {0} ahora?" },
            ["update.downloading"] = new[] { "Baixando atualização ({0})...", "Downloading update ({0})...", "Descargando actualización ({0})..." },
            ["update.noupdate"] = new[] { "O Backloggd Sync já está na versão mais recente ({0}).", "Backloggd Sync is already up to date ({0}).", "Backloggd Sync ya está en la versión más reciente ({0})." },
            ["update.failed"] = new[] { "Não foi possível verificar ou baixar a atualização: {0}", "Could not check or download the update: {0}", "No se pudo verificar o descargar la actualización: {0}" },
            ["btn.sponsor"] = new[] { "Apoiar no Ko-fi", "Support on Ko-fi", "Apoyar en Ko-fi" },
            ["btn.diag"] = new[] { "Exportar diagnóstico", "Export diagnostics", "Exportar diagnóstico" },
            ["diag.saved"] = new[] { "Diagnóstico salvo em:\n{0}\n({1} linha(s) de log). Confira o arquivo antes de enviar.", "Diagnostics saved to:\n{0}\n({1} log line(s)). Review the file before sharing.", "Diagnóstico guardado en:\n{0}\n({1} línea(s) de registro). Revisa el archivo antes de compartirlo." },
            ["diag.empty"] = new[] { "Diagnóstico salvo em:\n{0}\n(nenhum registro [BLS] encontrado no extensions.log).", "Diagnostics saved to:\n{0}\n(no [BLS] entries found in extensions.log).", "Diagnóstico guardado en:\n{0}\n(no se encontraron entradas [BLS] en extensions.log)." },
            ["diag.error"] = new[] { "Não foi possível gerar o diagnóstico: {0}", "Could not export diagnostics: {0}", "No se pudo exportar el diagnóstico: {0}" },
            ["opt.uninstalled"] = new[] { "Incluir jogos não instalados na sincronização", "Include uninstalled games in sync", "Incluir juegos no instalados en la sincronización" },
            ["badge.beta"] = new[] { "BETA", "BETA", "BETA" },
            ["opt.uninstalled.note"] = new[]
            {
                "Função em BETA: quando marcado, jogos não instalados da biblioteca entram na varredura automática e manual, respeitando as mesmas regras de comparação e sem sobrescrever dados iguais ou maiores no Backloggd.",
                "BETA feature: when enabled, uninstalled library games are included in automatic and manual scans, following the same comparison rules without overwriting equal or higher values on Backloggd.",
                "Función en BETA: cuando está marcado, los juegos no instalados de la biblioteca se incluyen en los análisis automáticos y manuales, respetando las mismas reglas de comparación y sin sobrescribir datos iguales o mayores en Backloggd."
            },
            ["btn.synclibrary"] = new[] { "Sincronizar biblioteca agora", "Sync library now", "Sincronizar biblioteca ahora" },
            ["libsync.running"] = new[] { "Sincronizando biblioteca com o Backloggd...", "Syncing library with Backloggd...", "Sincronizando biblioteca con Backloggd..." },
            ["libsync.progress"] = new[] { "Sincronizando ({0}/{1}): {2}", "Syncing ({0}/{1}): {2}", "Sincronizando ({0}/{1}): {2}" },
            ["libsync.busy"] = new[] { "Já existe uma sincronização em andamento. Aguarde terminar e tente novamente.", "A sync is already in progress. Wait for it to finish and try again.", "Ya hay una sincronización en curso. Espera a que termine e inténtalo de nuevo." },
            ["libsync.none"] = new[] { "Nenhum jogo pendente para sincronizar na biblioteca.", "No pending games to sync in the library.", "No hay juegos pendientes para sincronizar en la biblioteca." },
            ["libsync.summary"] = new[]
            {
                "Sincronização da biblioteca concluída.\n\nAnalisados: {0}\nEnviados: {1}\nAguardando vínculo: {2}\nFalhas: {3}",
                "Library sync finished.\n\nScanned: {0}\nSynced: {1}\nNeeds link: {2}\nFailed: {3}",
                "Sincronización de la biblioteca completada.\n\nAnalizados: {0}\nEnviados: {1}\nPendientes de vínculo: {2}\nFallos: {3}"
            },
            ["libsync.cancelled"] = new[] { "\n\n(Operação cancelada pelo usuário.)", "\n\n(Cancelled by user.)", "\n\n(Operación cancelada por el usuario.)" },
            ["status.synced"] = new[] { "último envio: {0} concluído(s)", "last send: {0} synced", "último envío: {0} sincronizado(s)" },
            ["opt.ignoresoftware"] = new[]
            {
                "Ignorar aplicativos/softwares (gêneros como Utilities, Software, Design & Illustration)",
                "Ignore apps/software (genres such as Utilities, Software, Design & Illustration)",
                "Ignorar aplicaciones/software (géneros como Utilities, Software, Design & Illustration)"
            },
            ["opt.ignorednames"] = new[]
            {
                "Jogos/aplicativos que nunca devem ser vinculados ou enviados (nomes separados por vírgula):",
                "Games/apps that must never be linked or sent (names separated by commas):",
                "Juegos/aplicaciones que nunca deben vincularse ni enviarse (nombres separados por comas):"
            },
            ["opt.pullhours"] = new[]
            {
                "Trazer horas maiores do Backloggd para o Playnite (e sessões para o GameActivity)",
                "Pull higher hours from Backloggd into Playnite (and sessions into GameActivity)",
                "Traer horas mayores de Backloggd a Playnite (y sesiones a GameActivity)"
            },
            ["link.searchbtn"] = new[] { "Buscar", "Search", "Buscar" },
            ["link.select"] = new[] { "Selecionar", "Select", "Seleccionar" },
            ["link.cancel"] = new[] { "Cancelar", "Cancel", "Cancelar" }
        };
    }
}
