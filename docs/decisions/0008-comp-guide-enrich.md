# ADR 0008 — Hub « Compos » passe 2 : guide enrichi (tierlists internes, tags, textes)

- **Statut** : **Proposé** (en attente de relecture avant back/front)
- **Date** : 2026-07-07
- **Lié à** : ADR 0007 (hub Compos), §4 modèle de données, ADR 0004 (rôles).

## Contexte

Le premier jet du hub Compos est fonctionnel. Cette passe **enrichit le guide de compo** sans
régénérer les vues qui marchent. Elle ajoute des données → une migration DbUp (`0007`). La vue
Conditions n'est pas touchée. Aucune donnée existante (tables vides) → ALTER sûrs.

## Décision (schéma — migration `0007_comp_guide_enrich.sql`)

### 1. Tierlist d'items interne au guide → **nouvelle table** `comp_item_tier`

```
comp_item_tier(id, comp_id FK, item_id FK,
               tier ENUM('S','A','B','C','X') NOT NULL DEFAULT 'X',
               sort_order INT NOT NULL DEFAULT 0,
               UNIQUE(comp_id, item_id))
```

- **Indépendante** de `comp_unit_item` (BiS par carry, conservée).
- Scopée au `comp` (comme `comp_augment`) → **pas** de `game_version_id` (le comp le porte déjà).
- `UNIQUE(comp_id, item_id)` : un item une seule fois dans la tierlist d'une compo.

### 2. Tierlist d'augments → **réutilise** `comp_augment` (colonnes ajoutées)

```
ALTER comp_augment ADD tier ENUM('S','A','B','C','X') NOT NULL DEFAULT 'X',
                   ADD sort_order INT NOT NULL DEFAULT 0
```

- **Seule** zone de saisie des augments (le sélecteur inline du builder est supprimé côté front).
- `priority` (0001) **conservée** (inoffensive) ; l'ordre effectif = `sort_order` au sein d'un tier.
- Section **dédiée en bas** du guide, remplissable à tout moment (y compris après création).

### 3. Tags de playstyle → **nouvelle table** `comp_tag`

```
comp_tag(id, comp_id FK, tag VARCHAR(48), UNIQUE(comp_id, tag))
```

- Vocabulaire **libre/extensible** (`fast 8`, `comeback`, `reroll`, `tempo`, `flex`, `high-roll`…),
  pas d'ENUM (réutilisé plus tard par filtrage + bot). Table plutôt que colonne : multi-valué,
  filtrable, indexé sur `tag`.
- Optionnels ; affichés en bandeau **en haut** du guide.

### 4. Trois zones de texte libres → **3e colonne** `comp.tips`

`comp` a déjà `rationale` + `notes` (0006). Ajout de **`tips TEXT NULL`** = troisième zone markdown
libre. Toutes optionnelles, éditables après création.

## Points tranchés

1. **Numéro de migration** : `0007` (prochain libre après `0006`).
2. **Pas de `game_version_id`** sur `comp_item_tier` / `comp_tag` : cohérent avec `comp_augment` /
   `comp_unit_item` (portée par le `comp`). Divergence assumée vs `comp_condition`/`unit_holding_tier`
   qui, eux, ne dépendent pas d'un `comp`.
3. **Palette de champions** (builder de guide) : **groupée par coût 1→5 + recherche**, **sans filtre**
   (une compo a des 4/5-cost). Un **filtre par coût optionnel** n'est ajouté **que** sur la palette des
   boards d'early. *(Pas d'impact schéma.)*

## Conséquences

- **Positif** : guide plus riche, tout optionnel/non bloquant ; tierlists internes réutilisent le
  composant tierlist partagé ; tags prêts pour le filtrage/bot.
- **À surveiller** : `comp_augment` a maintenant `priority` **et** `sort_order` (redondance douce ;
  `priority` pourra être retirée dans une future migration si jamais inutilisée).

## Suites (hors migration — après relecture)

- Domain → Application (DTOs) → Infrastructure (Dapper) → API, avec vérif rôles (écriture =
  Admin/Contributeur).
- Front : Tierlist pleine largeur, builder de plateau palette drag-and-drop, section augments
  dédiée, tags en bandeau, 3 zones de texte, édition des boards d'early + cartes compactes (3/ligne).
