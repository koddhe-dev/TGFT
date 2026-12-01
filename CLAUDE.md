# CLAUDE.md — TGFT (Training Group For Tactics)

Instructions de base pour travailler sur ce dépôt. Contexte complet dans
`docs/INSTRUCTIONS-PROJET-TFT.md` (la charte). En cas de doute, s'y référer.

---

## Vue d'ensemble

App open-source **auto-hébergée** pour aider un groupe de travail TFT à progresser :
guides de compos, mini-jeu « spotcheck », exercices, le tout doublé d'un **bot Discord**.
**Une instance = un groupe = un serveur** (mono-tenant, îlot isolé). Projet **greenfield**.

---

## Règles d'or (à lire avant de coder)

- **Mono-tenant.** Une instance ne sert qu'un seul groupe. **Pas** de logique multi-tenant,
  **pas** de table `Instance`/`Group` : la config d'instance (nom du groupe, guild Discord,
  clés) vit dans des **variables d'environnement**.
- **Données de jeu = CommunityDragon, sans clé.** *(Amendé par ADR 0003 — la charte disait
  Data Dragon, trop pauvre pour TFT : pas de liaison unit→trait, pas de seuils, pas d'icônes
  carrées.)* Les units/items/traits/augments viennent de **CommunityDragon**
  (`raw.communitydragon.org`, fichiers statiques, gratuits, sans clé) et sont **mis en cache
  dans MySQL** via un job de sync. Ne **pas** appeler l'API Riot à clé pour ça. L'API Riot à
  clé (stats de parties, RSO) est **phase 2+** uniquement.
- **Jamais de secret dans le repo.** Aucune clé/token commité. **Jamais** de clé de
  développement Riot en production (elle expire en 24 h et c'est interdit).
- **Dapper, pas EF Core.** Toute évolution de schéma = **nouveau script de migration DbUp**
  (SQL versionné, joué au démarrage). Ne jamais lancer de SQL à la main hors migration.
- **Images sur disque, pas en base.** On stocke le fichier sur un volume et on ne garde que
  le **chemin** (`image_path`) en MySQL. Pas de blob.
- **Conformité Riot.** Non-commercial ; garder le disclaimer ; pas de logos/marques Riot dans
  le branding ; interdiction d'afficher des win rates pour les Legends / augments de Legends.
  Détails en §11 de la charte.

---

## Stack technique

- **Backend** : C# / .NET, ASP.NET Core Web API, **Dapper** (micro-ORM).
- **Base de données** : MySQL (**InnoDB**, **utf8mb4**).
- **Migrations** : **DbUp** — scripts SQL versionnés, exécutés au démarrage.
- **Frontend** : Angular + TypeScript.
- **Bot Discord** : projet .NET, consomme la même API REST.
- **Auth** : Discord — **une app Discord par instance** = token du bot **+** identifiants OAuth2.
- **Packaging** : Docker + `docker-compose.yml` (api + mysql + bot [+ web]).
- **Repo** : **mono-repo** unique.
- **Licence** : MIT.

---

## Architecture — Clean Architecture

Dépendances orientées vers l'intérieur : `Api`/`Bot` → `Application` → `Domain` ;
`Infrastructure` implémente les ports définis dans `Application`.

- **Domain** — entités, value objects, règles métier. **Aucune** dépendance externe.
- **Application** — use cases, interfaces (ports) des repositories, DTOs.
- **Infrastructure** — repos **Dapper**, accès MySQL, migrations DbUp, **sync Data Dragon**,
  (phase 2) client API Riot.
- **Api** — ASP.NET Core Web API (controllers, auth, mapping).
- **Bot** — client bot Discord (consomme l'API).
- **Frontend** — application Angular.

Arborescence du mono-repo :

```
/Backend
  /Core
    /Domain
    /Application
  /Infrastructure
  /API                 (ASP.NET Core Web API, projet Api.csproj)
/DiscordBot            (projet Bot.csproj)
/Frontend             (Angular)
/db/migrations         (scripts SQL DbUp)
/docs                  (charte, ADRs)
docker-compose.yml
```

---

## Modèle de données (périmètre actuel)

Users + données Data Dragon + Compos + Spotcheck. **Ne pas** ajouter d'entités qu'aucune
feature du périmètre ne réclame.

- **Users** : `user` (id, discord_id, username, role, joined_at) ;
  `role` ∈ {Admin, Contributeur, Membre} (hiérarchique).
- **Data Dragon (synchronisé, versionné)** :
  - `game_version` (ddragon_version, set_label, is_current, synced_at) — **remplace** l'idée de
    « Set ». Nouveau Set = nouvelle `game_version` ; les anciennes compos restent valides.
  - `unit`, `trait`, `item`, `augment` — chacun `(#game_version_id, ddragon_id, name,
    image_path, …)`. `unit_trait` (n–n). Remplis par **upsert sur `ddragon_id`** (jamais à la main).
- **Compos** : `comp` (#game_version_id, name, tier, description, #created_by) ;
  `comp_unit` (#comp_id, #unit_id, star_level, is_carry, board_pos *[positioning, optionnel]*) ;
  `comp_unit_item` (#comp_unit_id, #item_id, priority) ; `comp_augment` (#comp_id, #augment_id, priority).
- **Spotcheck** *(refondu par ADR 0011 — mini-jeu de **choix d'augments**, pas de quiz `is_correct` :
  aucune bonne réponse unique)* : `spotcheck` (#game_version_id, stage `ENUM('2-1','3-2','4-2')`,
  title?, prompt?, #author_pick_augment_id, author_justification, #created_by, created_at) ;
  `spotcheck_image` (#spotcheck_id, image_path, ordering) — **≥ 1 image** ;
  `spotcheck_slot` (#spotcheck_id, slot_index 1..3, #first_augment_id, #second_augment_id? *[reroll]*) ;
  `spotcheck_attempt` (#spotcheck_id, #user_id, #chosen_augment_id, justification, created_at),
  `UNIQUE(spotcheck_id, user_id)`. `augment` porte en plus `effect_text` (Community Dragon / manuel).

Index attendus : sur chaque clé étrangère, sur `ddragon_id`, sur `game_version.is_current`.

---

## Conventions

- **Langue** : code, commentaires, commits, identifiants → **anglais**. Contenu destiné à la
  communauté et docs projet → **français**.
- **Commits** : petits, ciblés, orientés use case. Format conseillé : Conventional Commits
  (`feat:`, `fix:`, `chore:`…).
- **Décisions d'archi** : consignées en ADR courts dans `docs/decisions/`. Team Builder :
  encodage URL **et gestes du plateau** (placer / déplacer-échanger / retirer par drag-hors-plateau)
  = ADR 0002.
- **Périmètre** : ne pas devancer les besoins — pas de table/feature « au cas où ».

---

## Commandes (à compléter au fur et à mesure du scaffolding)

Squelette en place (solution `.slnx` .NET 10, `/Frontend` Angular 21, `/db/migrations`).

- **Backend** : `dotnet build TGFT.slnx` · `dotnet run --project Backend/API` (nécessite
  `ConnectionStrings__MySql`) · `dotnet test`.
- **Frontend** : `npm install` puis `npm start` dans `/Frontend` (proxy `/api` → `:5215` en dev,
  hot-reload). Le service Docker `web` est un **build de prod** (nginx statique) : un simple F5 ne
  montre **pas** les changements de source, il faut `docker compose up -d --build web`. Pour itérer,
  préférer `npm start`.
- **Migrations** : jouées automatiquement au démarrage de l'API (DbUp, scripts embarqués
  depuis `/db/migrations`).
- **Sync données** : au boot de l'API + chaque jour à 10h `Europe/Brussels`. Manuel :
  `POST /admin/sync`. Données servies par `GET /api/game-data`, icônes sous `/images/**`.
- **Hub Compos** (ADR 0007) : le **guide de compo** (`comp` enrichie) = source de vérité unique,
  3 vues (Tierlist drag-drop / Conditions organigramme / Early game boards + 2 tierlists) + page guide.
  API `/api/comps`, `/api/conditions`, `/api/early-boards`, `/api/holdings` (écriture = Contributeur/Admin).
  Réutilise les composants board partagés. `board_pos` retenu (§4). game-data expose `id`+`gameVersionId`.
- **Bot Discord** (ADR 0006) : se connecte à la gateway (`DISCORD_BOT_TOKEN`), commande `/board <url>`
  qui **rend les boards en image**. Décodage/résolution URL = **API** (`GET /api/board/resolve`, twin
  du codec front). Rendu = **bot** (ImageSharp, icônes du volume `images` partagé ro). Site→Discord :
  bouton Export → `POST /api/discord/export` → l'API transfère au bot (`/internal/post-board`, secret
  `BOT_INTERNAL_SECRET`) → post dans `DISCORD_CHANNEL_ID`. Le bot **consomme l'API**, jamais la DB.
- **Entraîneur positioning** (ADR 0005) : plateau du builder extrait en composants partagés
  (`GameDataStore`, `BoardStore`, `<app-board>`/`<app-pool>`/`<app-face-off>`). **Solo** = front
  stateless, 2 boards encodés dans l'URL. **1v1** = SignalR `/hub/duel`, état en mémoire
  (`DuelSessionManager`), serveur autoritaire (timer 20 s + phases). Créer = Contributeur/Admin.
  **Aucune table** (décision `board_pos` toujours à confirmer).
- **Spotcheck** (ADR 0011) : mini-jeu de **choix d'augments**. Un membre poste une situation
  d'armurerie (image + stage 2-1/3-2/4-2 + 3 augments proposés, reroll optionnel par slot + son pick
  et sa justification) ; les autres jouent (pick + justification), puis comparent — **pas de bonne
  réponse**. API `/api/spotchecks` (création/upload = Contributeur ; justifications visibles **après
  avoir joué**). Texte d'effet des augments (`augment.effect_text`) rempli par le sync **Community
  Dragon** (Data Dragon ne le fournit pas). Bot : `/spotcheck <id>` rend le visuel (2 rangées :
  premier choix + reroll), sans justifications.
- **Auth Discord** (ADR 0004) : OAuth2 web, session JWT en cookie httpOnly. Env :
  `DISCORD_CLIENT_ID/_SECRET/_REDIRECT_URI`, `AUTH_JWT_SECRET`. **1er user connecté = Admin**,
  les suivants = Membre ; policies `RequireMember/Contributor/Admin`. **Pas de bypass** : l'auth passe
  toujours par Discord (le dev-login a été retiré à la mise en ligne). **Blocage utilisateur**
  (`user.is_blocked`, migration 0012) : un Admin bloque/débloque via `PATCH /api/users/{id}/blocked` ;
  un user bloqué est refusé au login (redirect `/login?error=blocked`) et sa session en cours est
  rejetée à la requête suivante (contrôle dans `OnTokenValidated`). Un Admin ne peut pas se bloquer.
- **Stack complète** : copier `.env.example` → `.env`, régler les secrets, puis
  `docker compose up --build` (web sur `:4200`, api sur `:8080`, mysql).

---

## Avant d'agir — demander confirmation si

- introduction d'**EF Core**, d'un second store de données, ou d'un **ORM** autre que Dapper ;
- ajout d'une notion **multi-tenant** ou d'une table `Instance`/`Group` ;
- ajout d'un **service central/partagé** entre instances (contraire au modèle isolé) ;
- appel à l'**API Riot à clé** (réservé phase 2+) ;
- toute dépendance lourde ou changement d'architecture non prévu par la charte.
