# ADR 0009 — Onglet « Tier List » : tierlists d'augments et d'items

Statut : accepté · Date : 2026-07-07

## Contexte

Le groupe veut classer manuellement (théorycraft) les **augments** et les **items** sur
l'échelle maison **S / A / B / C / X**, comme les holdings de champions (ADR 0007) et les
tierlists internes des guides de compo (ADR 0008). Ce classement doit vivre dans un **onglet de
premier niveau** dédié, distinct de l'onglet Compos.

## Décision

### Un nouvel onglet top-level « Tier List », deux sous-onglets

- **Augments** — une tierlist unique. Un **filtre de rareté** multi-sélection
  (*Silver / Gold / Prismatic*) masque/affiche les icônes sans jamais les déclasser. Tout est
  affiché par défaut.
- **Items** — trois sous-sous-onglets indépendants : **Craftable** (`item.category = craftable`),
  **Emblème** (`emblem`), **Forgé** (`artifact`). Chacun a sa propre tierlist.

### Rareté ≠ rang de tierlist

`augment.tier` (TINYINT 1/2/3, posé au sync — ADR 0003) porte la **rareté** Data Dragon
(1 = Silver, 2 = Gold, 3 = Prismatic). C'est un **filtre**, pas le classement. Le rang de tierlist
reste l'ENUM `S/A/B/C/X` (`Domain.Comps.Tier`), stocké à part. Sur ces deux pages, le pire tier
s'**affiche `D`** (échelle S/A/B/C/D) via le champ `labels` du tiertray ; le **stockage reste `X`**
(pas de migration, enum partagé inchangé).

Layout **split** : lignes de tiers élargies à gauche, palette collée à droite (les autres pages
utilisaient toute la largeur ; celle-ci aussi désormais). Repli en pile sous 720 px (responsive).

### On ne stocke que le classement

Les données de référence (nom, icône, rareté, catégorie) existent déjà sur `augment` / `item`
(cache CommunityDragon). Deux tables n'ajoutent que le rang, calquées sur `unit_holding_tier` :

- `augment_tier (id, game_version_id, augment_id, tier, sort_order, note)`,
  `UNIQUE(game_version_id, augment_id)`.
- `item_tier (id, game_version_id, item_id, tier, sort_order, note)`,
  `UNIQUE(game_version_id, item_id)`.

**Pas** de colonne « catégorie » sur `item_tier` ni « rareté » sur `augment_tier` : elles vivent
sur `item` / `augment`. Les trois tierlists d'items sont des tranches disjointes d'`item_tier`,
filtrées par `item.category`. Index sur les FK et `game_version_id`, FK avec `ON DELETE CASCADE`.

### API — pattern « replace-whole » (comme les holdings)

On réutilise le pattern des holdings (`PUT` remplaçant toute la liste), plus simple que des
`PATCH /reorder` incrémentaux et déjà éprouvé :

- `GET /api/augment-tiers?gameVersionId=` — augments classés (rang + rareté + icône).
- `PUT /api/augment-tiers` — remplace toute la tierlist d'augments de la game version.
- `GET /api/item-tiers?gameVersionId=&category=` — items classés d'une catégorie.
- `PUT /api/item-tiers` — remplace la tranche d'une **catégorie** (le `DELETE` joint `item` pour ne
  toucher qu'une catégorie ; les deux autres restent intactes).

La **palette** (candidats non classés) vient de `GET /api/game-data` déjà chargé côté front
(`GameDataStore`) : pas de nouveaux endpoints de palette. Écriture = `Admin`/`Contributeur`
(policy API), lecture = `Membre`. Filtrage de rareté/catégorie côté serveur **et** front, jamais en
dur dans le template.

### Front — composant de tier-rows partagé

Le composant `app-tiertray` (`CompTiertray`, ADR 0008 : palette + lignes S→X + glisser-déposer,
`[(value)]`) est **réutilisé**. Deux entrées ajoutées : `editable` (lecture seule pour `Membre`,
pas de poignées de drag) et `visible` (prédicat masquant palette + chips hors filtre —
catégorie d'item ou raretés d'augment sélectionnées). Les pages Tier List l'enveloppent pour
charger depuis l'API et persister à chaque changement.

## Conformité Riot (§11)

Classement de théorycraft saisi à la main, **aucun win rate** — en particulier pour les augments.
Tout vient de Data Dragon (déjà synchronisé) + du classement du groupe. Rien via l'API à clé.

## Conséquences

- Nouveau schéma : `0009_augment_item_tierlists.sql`.
- `item_tier` partagée par les trois sous-onglets : l'écriture est **scopée par catégorie** pour ne
  pas écraser les autres tranches.
- Le `board_pos` / positioning ne concerne pas cette passe (icônes simples, pas de plateau).
