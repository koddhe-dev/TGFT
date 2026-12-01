# ADR 0011 — Spotcheck : mini-jeu de choix d'augments

Statut : accepté · Date : 2026-07-08

## Contexte

Le périmètre initial (charte §4) esquissait un `spotcheck` **générique** : un quiz avec
`spotcheck_answer.is_correct` (une bonne réponse). Le vrai besoin du groupe est différent : partager
et **débattre** de **choix d'augments** réels — un membre poste une situation d'armurerie, les autres
la **jouent** (choisissent, justifient), puis **comparent les justifications**. Il n'y a **pas de
bonne réponse unique**.

Contrainte technique clé : **Data Dragon `tft-augments.json` ne contient que `id`, `name`, `image`**
— pas le **texte d'effet** des augments, pourtant indispensable aux cartes (web + Discord).

## Décision

### Réconciliation avec la charte §4 : on remplace le quiz générique

Les tables `spotcheck*` de `0001` (`title`/`prompt`/`spotcheck_answer.is_correct`/
`spotcheck_attempt.chosen_answer_id`) n'étaient **branchées à aucun repository ni endpoint**
(greenfield). Elles sont **supprimées puis recréées** autour du design augments, plutôt que migrées.
**Le mode quiz `is_correct` n'est pas conservé** (aucun besoin du périmètre ne le réclame ; on ne
devance pas les besoins). S'il redevient utile, ce sera un mode **séparé**, dans un ADR ultérieur.

### Modèle de données (`0011_spotcheck_augments.sql`)

- `augment` : **+ `effect_text TEXT NULL`** (source = Community Dragon, fallback manuel).
- `spotcheck (id, game_version_id, stage ENUM('2-1','3-2','4-2'), title?, prompt?,
  author_pick_augment_id NOT NULL, author_justification NOT NULL, created_by?, created_at)`.
  **Le pick de l'auteur vit sur la ligne** → « auteur en premier » sans passer par un attempt.
- `spotcheck_image (id, spotcheck_id, image_path, ordering)` — **≥ 1 image** (garde API).
- `spotcheck_slot (id, spotcheck_id, slot_index 1..3, first_augment_id NOT NULL,
  second_augment_id NULL)` — 3 augments proposés ; le **reroll** (2ᵉ choix) est optionnel par slot.
  `NULL` = « reroll inconnu » (l'auteur ne savait pas ce qu'il y avait derrière).
- `spotcheck_attempt (id, spotcheck_id, user_id, chosen_augment_id, justification, created_at)`,
  `UNIQUE(spotcheck_id, user_id)` (rejouer met à jour). **Pas de `is_correct`.** Sert aussi la
  progression (« exercice réalisé »).

FKs augment → `augment.id`, `ON DELETE CASCADE` (comme `comp_augment`). Index sur chaque FK.

### Texte d'effet des augments (le point à ne pas rater)

Le **sync CommunityDragon existant** (ADR 0003) est étendu : le DTO `CdragonItem` expose désormais
`desc` + `effects`, et `ResolveAugmentsAsync` résout le texte via le `DescriptionCleaner` déjà en
place (tokens `@Value@` résolus depuis les `effects` numériques ; tokens non résolus **supprimés**
plutôt qu'affichés en bruit). La résolution est **isolée dans l'Infrastructure**. `effect_text` est
`COALESCE`é à l'upsert : une saisie manuelle survit à un sync qui renverrait `NULL`. Le champ est
exposé au front via `game-data` (porté par `GameEntity.description` de l'augment).

### API (`/api/spotchecks`, consommée par Angular ET le bot)

- `GET /api/spotchecks?gameVersionId=` — liste (image, stage, nb d'avis, « joué » du user courant).
- `GET /api/spotchecks/{id}` — détail jouable : images + stage + 3 slots (second nullable). **Ne
  contient ni le pick auteur ni aucune justification.**
- `POST /api/spotchecks/images` (Contributeur, multipart) — upload d'une image → chemin sur volume.
- `POST /api/spotchecks` (Contributeur) — création (validations : ≥ 1 image, stage valide, 3 first
  augments, pick auteur **parmi les options**, justification auteur).
- `POST /api/spotchecks/{id}/attempts` — jouer : `chosen_augment_id` (∈ options) + `justification`.
- `GET /api/spotchecks/{id}/justifications` — **auteur d'abord**, puis les attempts. **403 tant que
  le user n'a pas joué** ce spotcheck (on ne spoile pas).
- `GET /api/bot/spotchecks/{id}` — même détail pour le bot (gateway à secret partagé, ADR 0010).

Images uploadées : stockées sur **le même volume** que les icônes CommunityDragon
(`IImageUploadService`, nom généré, seul le **chemin** est en base — jamais de blob). Servies par le
handler statique `/images` existant.

### Front Angular

Onglet **Spotcheck** (`/spotcheck`). Trois écrans : **liste**, **création** (upload, stage, 3 slots
avec autocomplete augments + reroll optionnel, pick auteur + justification), **jeu** (image + stage
+ 3 cartes façon TFT, reroll par slot révélant le 2ᵉ choix ou « inconnu », sélection, justification,
validation → justifications auteur-d'abord). Composants réutilisables `AugmentCard` / `AugmentPicker`.

### Bot Discord

`/spotcheck <id>` → **2 rangées d'embeds séparées** : ligne 1 = image du spot + 3 cartes premier
choix (icône/nom/effet) ; ligne 2 = rerolls (slots vides = « inconnu »), affichée seulement si ≥ 1
reroll existe. **Aucune justification** — le bot pose le contexte visuel pour lancer le débat. Le bot
consomme l'API, jamais la DB.

## Conformité Riot (§11)

**Aucune bonne réponse, aucun win rate** nulle part. Données statiques via Data Dragon + Community
Dragon **sans clé**, cache local, pas de flood CDN. Aucun secret dans le repo. Présenté comme outil
d'**entraînement / théorycraft**.

## Conséquences

- Migration `0011_spotcheck_augments.sql` (drop + recreate des `spotcheck*`, ajout `effect_text`).
- Nouveau projet de tests `Backend/Tests` (xUnit) : validation de création, stages, résolution du
  texte d'effet.
- Pas de nouvelle variable d'env (upload réutilise `CommunityDragon:ImagesPath`).
- `PROJECT.md` n'existe pas dans le repo ; la charte de référence est `CLAUDE.md` (§ modèle de
  données), mise à jour pour refléter le Spotcheck augments.
