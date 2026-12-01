# ADR 0006 — Bot Discord : rendu des boards depuis une URL + export depuis le site

- **Statut** : Accepté
- **Date** : 2026-07-06
- **Lié à** : ADR 0002 (board + URL), ADR 0004 (auth), ADR 0005 (trainer), annexe du Prompt n°2.

## Contexte

Le bot était un scaffold vide. On veut : (1) qu'il se **connecte à Discord**, (2) qu'il **rende en
image** un board à partir de son **URL** (slash command), (3) que le **site** puisse **poster** un
scénario dans le salon du groupe. Rendu **statique de positions** uniquement (conforme §11).

## Décision

### Identification Discord (bot)
Le bot se connecte à la **gateway** avec un **token de bot** (`DISCORD_BOT_TOKEN`) et enregistre la
commande slash `/board url:<…>`. Sans token, le bot reste en ligne (endpoint interne) mais hors Discord.

### Où vit le décodage / le rendu
- **Décodage + résolution** de l'URL → icônes = **dans l'API** (`GET /api/board/resolve`), twin C# du
  codec front (ADR 0002). Une seule source de vérité ; le bot ne réimplémente pas le schéma.
- **Rendu image** = **dans le bot** (annexe : SkiaSharp *ou* ImageSharp → **ImageSharp**, 100 % managé,
  pas de dépendance native, OK en conteneur). Deux boards **face à face** (orientation combat, comme le
  site : adversaire retourné en haut, ruche continue). **Aucun texte** dans l'image → **aucune police**
  requise. Icônes lues sur le **volume `images` partagé** (monté en lecture seule), rempli par le sync
  de l'API.
- Le **bot consomme l'API** (`/api/board/resolve`), jamais la base directement (CLAUDE.md).

### Les deux sens
- **Discord → image** : `/board <url>` → le bot appelle `resolve`, rend, répond avec le PNG.
- **Site → Discord** : bouton *Export Discord* (Solo) → `POST /api/discord/export` (auth Membre) →
  l'API **transfère** au bot (`POST /internal/post-board`, réseau docker + secret partagé
  `BOT_INTERNAL_SECRET`) → le bot rend et poste dans `DISCORD_CHANNEL_ID`.

Le bot devient une petite **WebApplication** (endpoint interne + service hosted de la gateway). Son
port **n'est pas publié** : seul l'API l'atteint sur le réseau compose.

### Config (env, aucun secret commité)
`DISCORD_BOT_TOKEN`, `DISCORD_GUILD_ID` (commande instantanée), `DISCORD_CHANNEL_ID` (salon des
exports), `BOT_INTERNAL_SECRET` (API↔bot), `API_BASE_URL`, `CommunityDragon__ImagesPath` (volume).

## Conséquences

**Positif**
- Codec unique (API) ; le bot reste mince (fetch + draw + post).
- ImageSharp : pas de navigateur headless, image Docker légère (annexe : alternative Chromium écartée).
- Volume d'icônes partagé = rendu hors-ligne, rapide, sans re-télécharger.
- Aucune table, aucun secret commité.

**Négatif / à surveiller**
- Rendu sans police : étoiles = pastilles, pas de libellés dans l'image (les noms vont dans le message
  Discord). Suffisant pour lancer un débat.
- Le bot doit voir les icônes : dépend du montage du volume `images` (ro).
- `resolve` est anonyme (il ne révèle que des positions déjà contenues dans l'URL fournie).

## Hors périmètre
- Pas d'autres commandes (modération, stats), pas de RSO/API Riot, pas de win rates.
- Pas d'interactions Discord riches (boutons, etc.) ; une image + un message suffisent.
