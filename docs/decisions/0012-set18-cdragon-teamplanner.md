# ADR 0012 — Données de jeu Set 18 via le feed « teamplanner » CommunityDragon (PBE → live)

Statut : accepté · Date : 2026-07-31

## Contexte

Le Set 18 (Enchanted Wilds) est sur **PBE** depuis le 2026-07-28 ; le live n'arrive que mi/fin août.
On veut faire tourner l'app **sur les données Set 18 dès maintenant** (PBE), de façon à ce que le
passage au live soit un **changement de config uniquement** — zéro édition de code, zéro migration.

Le sync historique (ADR 0003) lisait le gros fichier `cdragon/tft/en_us.json` sur la patchline
`latest`. Or `latest` = **live** : il ne contient **pas** encore le Set 18. CommunityDragon sert en
revanche PBE **et** live avec la **même forme d'URL**, la seule différence étant le segment de
*patchline* (`pbe` vs `latest`).

Source retenue : le fichier **teamplanner**, léger et par-unité :

```
https://raw.communitydragon.org/<patchline>/plugins/rcp-be-lol-game-data/global/default/v1/tftchampions-teamplanner.json
```

C'est un objet JSON **clé par set** (`"TFTSet16"`, `"TFTSet17"`, `"TFTSet18"`, …). Chaque unité porte
`character_id`, `display_name`, `tier` (= coût), `traits[]`, `squareIconPath`, `squareSplashIconPath`.

### Faits vérifiés contre le service en direct (2026-07-31)

- Le feed **PBE** contient `TFTSet17` **et** `TFTSet18` → **multi-set** : il **faut filtrer** sur la
  clé cible, sinon on ingère le Set 17 par erreur.
- Le feed **live** (`latest`) ne contient que `TFTSet16` + `TFTSet17` (pas de Set 18).
- **Les `character_id` du PBE sont des noms de code obfusqués** (`DA_18_Xayah`, `DA_Gromp18_AP`,
  `DA_CrimsonRaptor18`…), **pas** `TFT18_*`. Au lancement, Riot les remplace par les ids publiés
  (`TFT18_Xayah`, …). ⇒ le `character_id` **change** entre PBE et live ; c'est inhérent à
  l'obfuscation PBE, hors de notre contrôle. Les **chemins d'icônes**, eux, portent déjà le vrai
  préfixe `TFT18_`.
- Résolution des icônes : un chemin `"/lol-game-data/assets/…"` se résout en **minuscules** sous la
  base `…/rcp-be-lol-game-data/global/default/` de la **même patchline** (le préfixe
  `/lol-game-data/assets/` correspond à `…/global/default/`). Vérifié : renvoie 200 sur PBE.

## Décision

### Un seul interrupteur : la section de config `GameDataSource`

Tout ce qui diffère entre PBE et live vit dans **un seul bloc** (`appsettings.json`, surchargé par
variables d'environnement `GameDataSource__*`) :

| Clé          | PBE (aujourd'hui) | Live (au lancement) |
|--------------|-------------------|---------------------|
| `Patchline`  | `pbe`             | **`latest`**        |
| `SetKey`     | `TFTSet18`        | `TFTSet18`          |
| `SetPrefix`  | `TFT18_`          | `TFT18_`            |
| `Status`     | `pbe_preview`     | **`live`**          |
| `FallbackFile` | *(vide)*        | *(vide)*            |

**Aucun** numéro de set, URL, préfixe ni clé n'est codé en dur ailleurs. Preuve : un `grep` de
`TFT18` / `TFTSet18` / `pbe` / `teamplanner` sur le code ne les trouve **que** dans
`GameDataSourceOptions.cs` (le bloc de config) et `CDragonTeamplannerSource.cs` (l'adaptateur qui les
lit) — plus les tests.

### Architecture (Clean Architecture)

- **Port** `Application/GameData/IGameDataSource` → `GameDataSourceResult` (DTOs *source-agnostic* :
  units + traits distincts + provenance).
- **Adaptateur** `Infrastructure/GameData/CDragonTeamplannerSource` : télécharge le teamplanner de la
  `{Patchline}`, sélectionne **uniquement** l'entrée `{SetKey}` (**échec bruyant** si la clé manque —
  message clair listant les clés dispo, code de sortie ≠ 0 en CLI), normalise, résout les URLs
  d'icônes avec la `{Patchline}`. `Normalize(...)` est **pur** (sans réseau) → testable.
- **Sync** `GameDataSyncService` : consomme le port, télécharge les icônes d'unités
  (`IconDownloader`), upsert transactionnel sur `(game_version_id, canonical_id)`. **Idempotent**
  (2ᵉ run = 0 changement, icônes déjà sur disque réutilisées).
- **CLI** : `dotnet run --project Backend/API -- sync-game-data` (jouable en conteneur /
  docker-compose) : joue les migrations, un sync, sort avec code ≠ 0 en cas d'échec. Kestrel ne
  démarre pas dans ce mode. `POST /admin/sync` (Admin) reste disponible.

### Schéma — migration additive `0013_game_data_source.sql`

- `game_version.ddragon_version` devient **NULL-able** (le teamplanner n'a pas de version par set →
  **NULL sur PBE**).
- `game_version` **+** `source` / `patchline` / `set_key` / `status` / `provisional` (provenance).
- **UNIQUE** sur `set_key` : le sync upsert un `game_version` par set (ddragon_version ne peut pas être
  la clé quand il est NULL).
- `unit` **+** `is_active` (soft-delete) : les unités qui quittent le roster (fréquent sur PBE) sont
  **désactivées**, **jamais** supprimées en dur — elles peuvent être référencées par des compos. Le
  read filtre `is_active = 1`. Les traits (données dérivées) restent en remplacement dur.

Non destructif et réversible (rollback manuel commenté en tête de script).

### Hors périmètre (volontaire, ADR ultérieur)

- **Augments** : tables laissées **vides**, rien de fabriqué.
- **Items** et **textes d'effet des traits** : absents de ce feed → laissés à une source ultérieure ;
  on ne bloque pas dessus.
- **Seuils de traits (breakpoints)** : absents du feed. **Non inventés** dans l'adaptateur. La table
  `trait_threshold` reste éditable ; un admin peut y semer des seuils **provisoires** si l'UI en a
  besoin. `game_version.provisional` + le label `Set 18 (PBE preview)` signalent l'aperçu côté UI.

### Repli (`FallbackFile`) — §6

Un dataset fait main servirait **uniquement** si la clé PBE manquait (fichier pas encore régénéré).
**Aucun fichier de ce type n'existe** dans le dépôt aujourd'hui → comportement par défaut = **échec
bruyant**. Si besoin un jour, poser un JSON à la forme du teamplanner et pointer `FallbackFile` dessus.

## Runbook — jour du lancement live

Le Set 18 est passé sur live (le feed `latest` contient `TFTSet18`). **Changer exactement deux
valeurs**, rien d'autre :

1. Dans `.env` :
   ```
   GAMEDATA_PATCHLINE=latest
   GAMEDATA_STATUS=live
   ```
   (`GAMEDATA_SET_KEY=TFTSet18` et `GAMEDATA_SET_PREFIX=TFT18_` **inchangés**.)
2. Relancer le sync :
   - soit `docker compose up -d` puis `docker compose run --rm api sync-game-data`,
   - soit `POST /admin/sync` (Admin).
3. Vérifier : `GET /api/game-data` renvoie `status: "live"`, `provisional: false`, `setLabel:
   "Set 18"`, et des `ddragonId` en `TFT18_*`. Les anciennes unités PBE (`DA_*`) sont **soft-flaggées**
   `is_active = 0` (roster remplacé), donc absentes du site ; conservées en base par sécurité.

**À ne PAS toucher** : aucun code, aucune migration, ni `SetKey`, ni `SetPrefix`, ni URL, ni numéro de
set. Le chemin de code est **identique** PBE ↔ live (prouvé par un test qui joue `Normalize` sur un
échantillon PBE **et** un échantillon à la forme live).

## Conséquences

- ✅ Le site tourne sur le Set 18 **dès le PBE** ; le passage live = 2 variables + un re-sync.
- ✅ Sync idempotent ; churn du roster PBE géré par soft-flag.
- ⚠️ Les `canonical_id` **changent** PBE → live (obfuscation Riot). Greenfield : aucune compo Set 18
  n'existe encore, donc rien à casser. Le re-sync au lancement remplace proprement le roster.
- ⚠️ Pas d'items/augments/seuils tant qu'une source ultérieure n'est pas branchée — builder en mode
  aperçu réduit sur PBE, assumé.

## Conformité Riot (charte §11)

Inchangée : données statiques CommunityDragon, sans clé, non commercial. Aucune donnée de winrate.
Le PBE est public ; aucun secret ni clé de dev Riot impliqués.
