# ADR 0007 — Hub « Compos » : 3 vues sur un unique guide de compo

- **Statut** : **Accepté** (divergences validées : migration `0006`, `description` supprimée, `tier` NOT NULL DEFAULT 'X')
- **Date** : 2026-07-07
- **Lié à** : §4 modèle de données, ADR 0002 (board + positions), ADR 0004 (rôles).

## Contexte

L'onglet **Compos** devient un hub de partage de connaissances. **3 vues** pointent toutes vers le
**même artefact** : le **guide de compo** (source de vérité unique). Les vues ne sont que des portes
d'entrée. Web uniquement ; l'API reste consommable par un futur bot.

État actuel : les tables `comp`, `comp_unit`, `comp_unit_item`, `comp_augment` existent (migration
0001) mais sont **vides** et **sans aucun code** (ni repo, ni API, ni front). On **étend** l'existant,
on ne duplique pas.

## Décision

### Hypothèses tranchées (issues du cahier des charges)

1. **Icône de tierlist** = une `unit` choisie **à la main** (`comp.icon_unit_id`, nullable). Jamais
   dérivée du carry ou d'un trait.
2. **Déclencheurs de Conditions** limités aux **items** en v1. `trigger_type` = enum extensible
   (`item` aujourd'hui ; `augment`/`emblem`/`anomaly` plus tard) pour éviter une remigration.
3. **Tierlist « compos early »** = les **early boards eux-mêmes** classés (`early_board.tier`). Pas
   d'entité « comp early » séparée.
4. **Tier contextuel** (vue Conditions) réutilise le vocabulaire S/A/B/C/X mais est **stocké et
   affiché indépendamment** : `comp_condition.contextual_tier` **n'écrit jamais** dans `comp.tier`.

### §4 confirmé — `board_pos`

`comp_unit.board_pos` (et les boards early) est **retenu**. On garde la **convention existante** du
builder / codec URL (ADR 0002) : une position lisible `VARCHAR(4)` du type `A1`…`G4` (7 colonnes ×
4 rangées), **pas** un index 0–27 ni un couple row/col. Cohérence avec le reste de l'app.

### Extension de `comp` (le « guide »)

Table `comp` déjà : `id, game_version_id, name, tier VARCHAR(2), description, created_by, created_at`.

Modifications (aucune donnée existante → sûr) :
- `tier` : `VARCHAR(2)` → **`ENUM('S','A','B','C','X') NOT NULL`** (demandé dès la création ;
  `DEFAULT 'X'` pour sécuriser l'ALTER, l'API impose la valeur).
- **Ajouts** : `icon_unit_id BIGINT UNSIGNED NULL` (FK `unit`, `ON DELETE SET NULL`),
  `rationale TEXT NULL` (markdown), `notes TEXT NULL` (markdown), `sort_order INT NOT NULL DEFAULT 0`
  (ordre **au sein d'un tier**, drag-and-drop), `updated_at DATETIME`.
- **`description` supprimée** au profit de `rationale` (redondant, table vide). *(À confirmer — cf.
  divergences.)*

`comp_unit` : on **confirme** `star_level`, `is_carry`, `board_pos`. `comp_unit_item.priority` et
`comp_augment.priority` existent déjà (priorité des items par carry / des augments).

### Vue 2 — Conditions (`comp_condition`)

Table dédiée, **indépendante** de la tierlist :

```
comp_condition(
  id, game_version_id FK, trigger_type ENUM('item') NOT NULL,
  trigger_item_id FK item, comp_id FK comp,
  contextual_tier ENUM('S','A','B','C','X') NOT NULL,
  note TEXT NULL, sort_order INT NOT NULL DEFAULT 0,
  created_by FK user, created_at, updated_at)
```

Un `trigger_item_id` peut viser **plusieurs** comps → l'organigramme génère une branche par ligne.

### Vue 3 — Early game

```
early_board(id, game_version_id FK, name, tier ENUM(S..X) NOT NULL,
            note TEXT NULL, sort_order INT, created_by FK, created_at, updated_at)

early_board_unit(id, early_board_id FK, unit_id FK, star_level, board_pos)

early_board_comp(early_board_id FK, comp_id FK, importance_order INT,
                 PRIMARY KEY(early_board_id, comp_id))

unit_holding_tier(id, game_version_id FK, unit_id FK, tier ENUM(S..X),
                  sort_order INT, note TEXT NULL, UNIQUE(game_version_id, unit_id))
```

### Migrations

Un script **DbUp** versionné (SQL, pas d'auto-génération), prochain numéro libre = **`0006_comps_hub.sql`**
(le dossier va jusqu'à 0005 ; la numérotation des migrations est indépendante de celle des ADR).
FK + index sur chaque `game_version_id` et chaque FK. Idempotent autant que possible.

### API & rôles

REST sous `/api/comps`, `/api/conditions`, `/api/early-boards`, `/api/holdings`. **Écriture réservée
à `Admin`/`Contributeur`** (policy `RequireContributor`, ADR 0004), lecture ouverte aux membres
authentifiés. DTOs dédiés en Application, aucun leak d'entité Domain.

### Front Angular

Onglet **Compos** + routing 3 sous-vues (Tierlist / Conditions / Early game) + page **Guide complet**.
Édition (drag-and-drop tierlist, formulaires) visible seulement pour Admin/Contributeur. Textes FR.

## Conséquences

- **Positif** : une seule source de vérité (le guide) ; 3 vues = simples projections. Extensible
  (`trigger_type`). Tout rattaché à `game_version`. Réutilisable par un futur bot.
- **À surveiller** : beaucoup de nouvelles tables (7) — mais chacune est réclamée par une vue du
  périmètre. `board_pos` en `VARCHAR(4)` suppose la géométrie 7×4 actuelle.

## Divergences à confirmer (avant migrations)

1. **Numéro de migration** : j'utilise `0006_comps_hub.sql` (prochain libre), le cahier des charges
   suggérait `0007` — les migrations et les ADR ont des séquences séparées. OK ?
2. **`comp.description`** : je propose de la **supprimer** (remplacée par `rationale`), table vide.
   Sinon je la garde inutilisée. Ton choix ?
3. **`comp.tier`** passe **NOT NULL DEFAULT 'X'** (imposé à la création par l'API). OK ?

## Alternatives écartées

- Table « guide » séparée de `comp` → dupliquerait la source de vérité ; rejeté (on enrichit `comp`).
- Entité « comp early » distincte → l'early board **est** l'unité classée (hypothèse 3).
- Nœuds d'organigramme positionnés à la main → l'organigramme est **dérivé** des `comp_condition`.
