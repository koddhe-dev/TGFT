# ADR 0010 — Bot Discord : tierlists en image & sync des guides de compos

Statut : accepté · Date : 2026-07-08

## Contexte

Le bot (ADR 0006) ne savait rendre qu'un board depuis une URL. On veut lui donner de vraies
commandes de groupe : poster des **tierlists en image**, répondre au **tier d'un augment**, et
**synchroniser un channel par compo** avec le guide complet + l'image du board.

Contraintes (charte §5/§7bis/§11) : le bot **ne touche jamais la base**, il consomme la **même API
REST** (source de vérité unique) et il est **outbound-only** ; **aucun win rate** (tiers = théorycraft
manuel S/A/B/C/X) ; mono-tenant, config par variables d'environnement.

## Décision

### 1. Rendu image côté API (SkiaSharp écarté au profit d'ImageSharp)

Le rendu PNG se fait **côté API/Infrastructure**, pas dans le bot : la lib d'images
(`SixLabors.ImageSharp` + `ImageSharp.Drawing`) est déjà maîtrisée (le bot rendait déjà les boards),
elle est cross-plateforme et sans navigateur headless (léger pour les self-hosters). Le rendu reste
ainsi **réutilisable par le web** plus tard et respecte « source de vérité unique ». Le bot ne fait
que **récupérer l'image via l'API et la poster**.

Port `IImageRenderService` (Application) → `ImageRenderService` (Infrastructure), qui compose les
icônes déjà sur le **volume disque** (`image_path`, sync CommunityDragon). Les libellés texte (lettre
de tier, noms) utilisent une police **système** (`SystemFonts`) — l'image Docker de l'API installe
`fonts-dejavu-core`.

Endpoints (anonymes, comme `/api/board/resolve` et `/api/game-data` : l'image est de toute façon
postée publiquement dans Discord) :

- `GET /api/images/tierlist?type=&gameVersionId=&rarity=` — `type` ∈
  `compos | augments | items-craftable | items-emblem | items-forged`. `rarity` (augments) filtre
  1/2/3 (Silver/Gold/Prismatic). `gameVersionId` défaut = `is_current`.
- `GET /api/images/comp/{id}/board` — le plateau hexagonal d'une compo (unités, étoiles, carry mis
  en évidence, items par carry).

### 2. Mapping Discord persisté, exposé par l'API

Le bot **n'invente rien** : l'idempotence passe par un mapping stocké côté API (tables Infra +
migration DbUp `0010`).

```
discord_channel_map(id, game_version_id, kind ENUM(comp|tierlist_compos|tierlist_augments|
                    tierlist_items), comp_id NULL, channel_id BIGINT, UNIQUE(game_version_id,kind,comp_id))
discord_published_message(id, channel_id BIGINT, message_id BIGINT, comp_id NULL, posted_at)
```

`comp_id` participe à l'unicité via une **colonne générée** `comp_key` (0 quand NULL) car MySQL
n'agrège pas les NULL dans un index UNIQUE.

### 3. Passerelle bot ↔ API protégée par secret partagé

Le bot n'a pas de session utilisateur. Les endpoints qu'il consomme (mapping, résolution de rôle,
données pour l'autocomplete/`/augment`, guides de compo) vivent sous **`/api/bot/**`** et sont
protégés par l'en-tête **`X-Bot-Secret`** (= `BOT_INTERNAL_SECRET`, déjà utilisé pour l'export
site→Discord). Réseau compose interne uniquement, cohérent avec `/internal/post-board`.

- `GET /api/bot/current-version`, `GET /api/bot/augments`, `GET /api/bot/items`,
  `GET /api/bot/comps`, `GET /api/bot/comps/{id}` (guide complet).
- `GET /api/bot/role?discordId=` → rôle applicatif (`Admin`/`Contributeur`/`Membre`) pour autoriser
  les commandes destructives.
- CRUD minimal `channel-map` / `published-messages`.

### 4. Structure Discord & deux commandes de sync

- **Ensure-or-create** idempotent : catégories `Tier Lists` / `Compos` (noms configurables), channels
  `tierlist-compos|augments|items` + un channel par compo. Retrouve l'existant par le mapping (à
  défaut par nom), ne crée que le manquant.
- `/compos sync` (incrémental) : crée seulement les channels de compos manquants, **ne touche pas** à
  l'existant.
- `/compos rebuild` (total) : pour chaque compo, **supprime les messages postés par le bot** (ids du
  mapping, suppression par id → contourne la limite bulk-delete 14 jours) puis repost ; **conserve la
  discussion humaine**. Archive/supprime le channel d'une compo disparue. **Réservé Admin/Contributeur.**

### 5. Rôles

Lecture (`/tierlist`, `/augment`, `/item`) **ouverte**. Création/suppression (sync, rebuild, gestion
de channels) **réservée Admin/Contributeur** : le bot résout le rôle via `/api/bot/role` à partir du
`discord_id` de l'appelant.

## Conséquences

- Nouveau besoin de persistance ⇒ endpoint API + table DbUp (jamais d'accès DB dans le bot). ✓
- Le rendu image est un service Infrastructure réutilisable (web phase 2). ✓
- Config Discord requise (self-hosters) : permissions **Manage Channels, Manage Messages, Send
  Messages, Embed Links, Attach Files, Read Message History** ; intent **Guilds** (Message Content
  non requis) ; scopes `bot` + `applications.commands`. Env vars documentées dans le README.
- Aucun win rate affiché (§11). ✓
