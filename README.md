# TGFT — Training Group For Tactics

Application open-source **auto-hébergée** pour aider un groupe de travail **TFT** à progresser :
builder de compos, entraîneur de positioning (solo + 1v1 temps réel), le tout doublé d'un **bot
Discord**. **Une instance = un groupe = un serveur Discord** (mono-tenant, îlot isolé).

> Non-commercial. Ce projet n'est ni approuvé ni sponsorisé par Riot Games (voir §11 de la charte).
> Données de jeu via **CommunityDragon** (statique, sans clé). Pas de win rates de Legends/augments.

---

## Sommaire

- [Fonctionnalités](#fonctionnalités)
- [Stack](#stack)
- [Démarrage rapide (Docker)](#démarrage-rapide-docker)
- [Mode développement](#mode-développement)
- [Variables d'environnement](#variables-denvironnement)
- [Configurer l'auth Discord (login)](#configurer-lauth-discord-login)
- [Configurer le bot Discord](#configurer-le-bot-discord)
- [Dépannage](#dépannage)
- [Architecture & décisions](#architecture--décisions)

---

## Fonctionnalités

- **Team Builder** — plateau hexagonal, unités / étoiles / items / augments, panneau de synergies en
  direct. L'état complet du board est **encodé dans l'URL** (permalink partageable, ADR 0002).
- **Hub Compos** (ADR 0007) — un **guide de compo** unique décliné en 3 vues : **Tierlist**
  (drag-and-drop pour les contributeurs), **Conditions** (« tel item rend telle compo `<tier>` », en
  organigramme), **Early game** (boards d'ouverture + tierlists boards & holdings). Clic → guide complet.
- **Entraîneur de positioning** (ADR 0005) :
  - **Solo** — édite les deux boards (le tien + l'adverse) sans timer ; l'URL encode toute la
    situation ; vue **combat** face à face (ruche continue, lignes de front imbriquées).
  - **1v1 temps réel** — SignalR, serveur autoritaire : préparation → scouting chronométré →
    révélation face à face → débat écrit → rejouer. Maintiens **Espace** pour voir l'adversaire.
- **Auth Discord** (ADR 0004) — OAuth2 web, session JWT en cookie. 1er utilisateur connecté = Admin,
  rôles hiérarchiques (Admin > Contributeur > Membre). L'Admin peut **bloquer/débloquer** un compte.
- **Bot Discord** (ADR 0006, 0010) — `/board <url>` (rendu d'un board), `/tierlist` (image d'une tier
  list dans son salon), `/augment` & `/item` (tier défini, en autocomplete), `/compos sync|rebuild`
  (un salon par compo avec board + guide), et **export depuis le site**. Rendu des images **côté API**.

---

## Stack

- **Backend** : C# / .NET 10, ASP.NET Core Web API, **Dapper**, **DbUp** (migrations SQL versionnées).
- **Base** : MySQL 8 (InnoDB, utf8mb4).
- **Temps réel** : SignalR (1v1).
- **Frontend** : Angular 21 + TypeScript.
- **Bot** : .NET 10, **Discord.Net** + **ImageSharp** (rendu des boards). Consomme l'API REST.
- **Packaging** : Docker + `docker-compose.yml` (mysql + api + web + bot).

---

## Démarrage rapide (Docker)

Prérequis : **Docker Desktop**.

```bash
cp .env.example .env      # puis éditer les secrets (voir plus bas)
docker compose up -d --build
```

- Web : http://localhost:4200
- API : http://localhost:8080
- MySQL : interne. Le bot n'expose pas de port (réseau interne uniquement).

Les **migrations** DbUp et la **synchro des données de jeu** (CommunityDragon) tournent
automatiquement au démarrage de l'API.

> À chaque changement de **code**, il faut reconstruire : `docker compose up -d --build`.
> Puis **Ctrl+F5** dans le navigateur (le service `web` est un build de prod servi par nginx — un
> simple F5 ne montre pas les changements).

Commandes utiles :

```bash
docker compose ps                 # état des conteneurs
docker compose logs api -f        # logs API en direct
docker compose logs bot --tail 30 # logs du bot
docker compose down               # tout arrêter
```

---

## Mode développement

Bien plus rapide pour coder (rechargement auto du front, pas de rebuild) :

```bash
docker compose up -d mysql api    # garder base + API dans docker
cd Frontend && npm install && npm start   # front en dev sur http://localhost:4200
```

Le proxy dev route `/api`, `/images` et `/hub` vers l'API (`:5215` en dev backend, ou `:8080` docker).

- Tu changes le **front** → la page se recharge seule.
- Tu changes le **backend** (C#) → `docker compose up -d --build api`.

L'authentification passe **toujours** par Discord (aucun bypass) : il faut une app Discord et un
`DISCORD_REDIRECT_URI` valide, même en dev. Le **1er** utilisateur connecté devient **Admin**.

---

## Variables d'environnement

Copier `.env.example` → `.env`. **Aucun secret n'est commité.**

| Variable | Rôle |
|---|---|
| `MYSQL_*` | Base de données. |
| `SYNC_TIMEZONE`, `SYNC_HOUR` | Heure de la synchro quotidienne des données de jeu. |
| `DISCORD_CLIENT_ID` / `_SECRET` / `_REDIRECT_URI` | **Login** OAuth2 des utilisateurs (site). |
| `AUTH_JWT_SECRET` | Signature du cookie de session. **Requis en prod** (`openssl rand -base64 48`). |
| `ASPNETCORE_ENVIRONMENT` | `Production` en ligne (cookies `Secure`, HTTPS requis). |
| `DISCORD_BOT_TOKEN` | **Token du bot** (gateway). Vide = bot hors-ligne. |
| `DISCORD_GUILD_ID` | Serveur où enregistrer les commandes instantanément. |
| `DISCORD_CHANNEL_ID` | Salon où le site poste les exports. |
| `BOT_INTERNAL_SECRET` | Secret partagé API ↔ bot : export **et** passerelle `/api/bot/**` (ADR 0010). |
| `DISCORD_CATEGORY_TIERLISTS` / `_COMPS` | Noms des catégories gérées par le bot (défaut `Tier Lists` / `Compos`). |
| `DISCORD_PRUNE_ORPHAN_COMPS` | `/compos rebuild` supprime les salons de compos disparues (défaut `false`). |

> **Login** (`CLIENT_ID`/`SECRET`) et **bot** (`BOT_TOKEN`) sont **deux choses différentes** de la
> **même** application Discord.

---

## Configurer l'auth Discord (login)

1. https://discord.com/developers/applications → **New Application** (ou ton app existante).
2. **OAuth2** → copie **Client ID** + **Client Secret** → `.env`.
3. **OAuth2 → Redirects** → ajoute exactement `http://localhost:4200/api/auth/callback`
   (= `DISCORD_REDIRECT_URI`). **En ligne**, remplace par ton domaine public en **https**, p. ex.
   `https://tgft.mon-domaine.fr/api/auth/callback`, et mets la même valeur dans `.env`.

---

## Mise en ligne (checklist)

1. **Domaine + HTTPS** : place un reverse proxy (Caddy/nginx/Traefik) en TLS devant le service `web`
   (port 80). Les cookies de session sont `Secure` dès que la requête est en https.
2. **`.env` de prod** : `ASPNETCORE_ENVIRONMENT=Production`, `AUTH_JWT_SECRET` long et aléatoire
   (`openssl rand -base64 48`), mots de passe MySQL forts, `BOT_INTERNAL_SECRET` aléatoire.
3. **Redirect Discord** : `DISCORD_REDIRECT_URI` = `https://<ton-domaine>/api/auth/callback`, ajouté à
   l'identique dans **OAuth2 → Redirects** de l'app Discord.
4. **Premier login = Admin** : la 1ʳᵉ personne qui se connecte devient Admin. Connecte-toi en premier.
5. **Contrôle d'accès** : depuis **Utilisateurs**, l'Admin peut **bloquer** tout compte indésirable
   (refusé au login, session coupée à la requête suivante) et le **débloquer**. Un Admin ne peut pas
   se bloquer lui-même. Aucun accès de test/bypass n'existe : tout passe par Discord.
6. `docker compose up -d --build`. Les migrations DB (dont `0012`) s'appliquent au démarrage de l'API.

---

## Configurer le bot Discord

1. **Bot** (menu gauche) → **Reset Token** → copie → `DISCORD_BOT_TOKEN` dans `.env`.
   ⚠️ Le token est un secret : ne le commite/partage jamais. En cas de fuite, **Reset Token**.
2. **Inviter le bot sur ton serveur** — ouvre (remplace `APP_ID` = Application ID) :
   ```
   https://discord.com/oauth2/authorize?client_id=APP_ID&scope=bot+applications.commands&permissions=125968
   ```
   (`125968` = Gérer les salons + Gérer les messages + Voir le salon + Envoyer des messages +
   Intégrer des liens + Joindre des fichiers + Voir l'historique — requis pour créer les
   catégories/salons et rafraîchir les guides, ADR 0010.)
   L'**intent Guilds** suffit (**Message Content non requis**) : rien à activer côté Portal.
3. **IDs** — active le **Mode développeur** (Paramètres → Avancés). Clic droit sur le **serveur** →
   Copier l'identifiant → `DISCORD_GUILD_ID`. Clic droit sur le **salon** → Copier l'identifiant →
   `DISCORD_CHANNEL_ID`.
4. `docker compose up -d --build bot`.

Vérifier : `docker compose logs bot --tail 10` doit afficher
`Slash commands registered on guild <ton serveur>` + `Gateway: Ready`.

Utilisation :
- `/board url:<URL de scénario du site>` → le bot répond avec l'image du board.
- `/tierlist type:<Compositions|Augments|Objets…> [rarete:]` → poste l'image de la tier list dans
  son salon dédié (catégorie **Tier Lists**, créée au besoin). Lecture ouverte à tous ; la **création**
  du salon est réservée Admin/Contributeur (sinon l'image est postée dans le salon courant).
- `/augment augment1:<recherche>` (jusqu'à 3, **autocomplete** → pas de faute possible) → renvoie le
  **tier défini** (S/A/B/C/X) + la rareté de chaque augment. `/item` fait pareil pour les objets.
- `/compos sync` — crée **uniquement** les salons de compos manquants (catégorie **Compos**).
- `/compos rebuild` — rafraîchit **tous** les guides : supprime les messages du bot puis reposte
  (la discussion humaine est **conservée**). **Réservé Admin/Contributeur.**
- Sur le site (Solo) : bouton **Export Discord** → poste l'image dans `DISCORD_CHANNEL_ID`.

> Les rôles (Admin/Contributeur/Membre) sont résolus par l'API à partir du `discord_id` de
> l'appelant : connecte-toi au moins une fois sur le site pour que ton rôle existe.

---

## Dépannage

### ⚠️ `/board` répond « L'application ne répond plus » — horloge du PC désynchronisée

**Symptôme** : dans Discord, la commande `/board` affiche immédiatement *« L'application ne répond
plus »*. Dans les logs du bot :

```
/board handler failed
System.TimeoutException: Cannot defer an interaction after 3 seconds!
```

**Cause** : ce n'est **pas** un bug du code. Discord donne **3 secondes** pour accuser réception
d'une interaction, en comparant l'heure de l'interaction (**heure des serveurs Discord**) à l'heure
**de ta machine**. Si l'horloge de ton PC est en **avance** (ne serait-ce que de quelques secondes),
Discord.Net calcule un délai déjà > 3 s et **refuse** la réponse. Docker hérite de l'horloge de
l'hôte, donc le conteneur est décalé pareil.

**Diagnostic** — comparer l'heure du PC à l'heure réelle :

```bash
echo "PC  : $(date -u '+%H:%M:%S')"
curl -sI https://discord.com | grep -i '^date:'   # heure réelle (serveur)
```

Un écart de plus de ~2 s suffit à casser la commande. (Vu en pratique : PC **17 s en avance**.)

**Correctif** — resynchroniser l'horloge Windows :

- **Interface** : clic droit sur l'horloge → *Régler la date/l'heure* → *Régler l'heure
  automatiquement* **OFF puis ON** → *Synchroniser maintenant*.
- **PowerShell (admin)** :
  ```powershell
  net start w32time
  w32tm /resync /force
  ```

Pas besoin de relancer le bot : le conteneur suit l'horloge de l'hôte. Retape `/board`.

> Astuce : sur Docker Desktop / WSL2, l'horloge de la VM peut dériver **après une mise en veille**.
> Si `/board` recasse après un réveil du PC, resynchronise l'horloge (et/ou redémarre Docker Desktop).

### Le bot est connecté mais `/board` n'apparaît pas dans Discord

- La commande est enregistrée **en global** si `DISCORD_GUILD_ID` est vide → jusqu'à **1 h** de délai.
  Renseigne `DISCORD_GUILD_ID` pour un enregistrement **instantané** sur ton serveur.
- Vérifie que le bot est bien **invité** sur le serveur (log `Guild <id> not found` = pas invité).

### L'export depuis le site échoue (502/503)

- **503** côté bot : `DISCORD_CHANNEL_ID` manquant.
- **502** côté API : bot injoignable ou token/salon absent. Vérifie `docker compose logs bot`.

### Je ne vois pas mes changements après un rebuild

Le service `web` est un **build de prod** (nginx). Après `docker compose up -d --build`, fais
**Ctrl+F5** (cache navigateur). Pour itérer vite, utilise le [mode développement](#mode-développement).

---

## Architecture & décisions

Clean Architecture : `Domain` ← `Application` ← `Infrastructure`/`Api` ; `Bot` et `Frontend`
consomment l'API. Détails et arbitrages dans les **ADR** :

- `docs/decisions/0001-ddragon-sync.md` — synchro des données de jeu.
- `docs/decisions/0002-board-url-encoding.md` — board encodé dans l'URL + gestes du plateau.
- `docs/decisions/0003-communitydragon-data-source.md` — source de données (CommunityDragon).
- `docs/decisions/0004-discord-auth.md` — authentification Discord.
- `docs/decisions/0005-positioning-trainer.md` — entraîneur Solo + 1v1.
- `docs/decisions/0006-discord-bot.md` — bot Discord (rendu d'images + export).
- `docs/decisions/0007-comps-hub.md` — hub Compos (guide + 3 vues).
- `docs/decisions/0008-comp-guide-enrich.md` — enrichissement du guide de compo.
- `docs/decisions/0009-augment-item-tierlists.md` — onglet Tier List (augments & objets).
- `docs/decisions/0010-discord-tierlists-comp-sync.md` — tierlists en image & sync des compos (bot).

Charte complète du projet : `docs/INSTRUCTIONS-PROJET-TFT.md`. Règles de contribution : `CLAUDE.md`.

Licence : **MIT**.
