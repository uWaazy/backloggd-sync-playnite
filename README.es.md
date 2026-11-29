# Backloggd Sync


Plugin de Playnite que envia tus sesiones de juego, estado, nota y plataforma a tu diario de [Backloggd](https://backloggd.com).

> **No oficial.** Sin relacion con Backloggd ni aprobado por el.

[English](README.md) | [Portugues](README.pt-BR.md)

## Vista previa

![Menu contextual e integracion de Backloggd Sync](assets/preview-menu.png)

![Ajustes de Backloggd Sync](assets/preview-settings.png)

## Que hace

- **Tiempo por dia:** al cerrar un juego, la sesion se suma a ese dia dentro de un Log llamado **Playnite** en el diario del juego. Tus propios Logs nunca se modifican.
- **Estado:** el estado de finalizacion de Playnite pasa a Played, Playing o Backlog (reconocido por nombre en portugues, ingles y espanol). Solo se envia cuando cambia en Playnite.
- **Nota:** la puntuacion de usuario de Playnite (0-100) pasa a nota de 1 a 10 (medias estrellas). Solo se envia cuando cambia.
- **Plataforma:** los juegos de PC (Steam, Epic, Game Pass...) pasan a *Windows PC*; las consolas usan su propia plataforma. Solo se rellena cuando el Log aun no tiene una, asi se respeta tu eleccion.
- **Seguro por diseno:** cada envio graba un valor exacto para el dia y luego lee el sitio para confirmarlo. Los fallos quedan en cola y se reintentan; enviar lo mismo dos veces no suma el tiempo dos veces.
- **Vinculo:** los juegos se reconocen por titulo exacto y ano de lanzamiento. Si no hay certeza, clic derecho en el juego > **Backloggd Sync > Vincular juego de Backloggd...** y elige el correcto; todo lo pendiente de ese juego se envia justo despues.
- Menus y mensajes en portugues, ingles y espanol.

## Instalar

1. Descarga el `.pext` desde [Releases](../../releases) y abrelo (o arrastralo a Playnite).
2. Playnite > **Ajustes > Extensiones > Generic > Backloggd Sync**.
3. Pulsa **Iniciar sesion en Backloggd**, inicia sesion en la ventana y cierrala. Debe aparecer *Conectado como <tu nombre>*.

Cada release indica el SHA-256 del `.pext` para que lo compares con el archivo descargado.

## Ajustes

- **Enviar automaticamente al cerrar un juego**
- **Enviar el tiempo jugado:** una sesion por dia en el Log `Playnite` del diario
- **Traer horas mayores de Backloggd a Playnite:** actualiza el tiempo en Playnite (solo aumenta, nunca reduce) y fusiona sesiones con fecha en GameActivity
- **Enviar el estado:** Jugado, Jugando, Backlog
- **Enviar la nota:** puntuacion de usuario (medias estrellas) y Favorito (= 5 estrellas), bidireccional cuando no haya nota en Playnite
- **Sincronizar resenas/comentarios:** sincronizacion bidireccional entre Notas de Playnite y resenas en Backloggd
- **Marcar el trofeo (Mastered):** marca cuando el 100% de los logros esten desbloqueados (SuccessStory)
- **Incluir juegos no instalados en la sincronizacion (Beta):** incluye juegos no instalados en el analisis, con boton **Sincronizar biblioteca ahora** y barra de progreso cancelable
- **Ignorar aplicaciones/software:** omite generos de utilidades/software y lista personalizada separada por comas
- **Exportar diagnostico**, **Buscar actualizaciones**, **Enviar pendientes ahora** y lista de **Pendientes** en vivo con portada y ano de Playnite

Por juego (clic derecho > **Backloggd Sync**): vincular el juego (con vista previa de portada), enviar estado/nota ahora o no enviar nunca este juego.

## Como reportar problemas

Abre una [issue](../../issues/new/choose) con las versiones del plugin y de Playnite y lo que paso. Adjunta las lineas con `[BLS]` de `%AppData%\Playnite\extensions.log`. Incluyen nombres de juegos y fechas, pero no contrasenas ni cookies; revisalas antes de compartirlas.

## Apoyo

Si este plugin te resulta útil y quieres apoyar su desarrollo continuo:

[![Apoyar en Ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/uWaazy)

## Licencia

MIT. Ver [LICENSE](LICENSE).

## Mas Proyectos para Playnite por uWaazy

- [Dune Crimson (Tema Desktop)](https://github.com/uWaazy/dune-crimson) — Tema desktop con tarjetas nativas de sincronizacion y logros para **Backloggd Sync**, **Your Gamer Profile Sync** y **Local Achievements**
- [Your Gamer Profile Sync](https://github.com/uWaazy/ygp-sync-playnite) — Sincronizacion de tiempo, estado y nota con Your Gamer Profile (tambien integrado en Dune Crimson)
- [Local Achievements](https://github.com/uWaazy/Local-Achievements-Playnite) — Seguimiento y notificaciones de logros locales en Playnite (tambien integrado en Dune Crimson)
