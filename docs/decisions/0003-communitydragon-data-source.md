# ADR 0003 — Source des données de jeu : CommunityDragon (au lieu de Data Dragon)

- **Statut** : Accepté
- **Date** : 2026-07-05
- **Amende** : ADR 0001 (le heartbeat et la source changent), la règle d'or
  « Données de jeu = Data Dragon » de `CLAUDE.md`.
- **Motivé par** : feature « Team Builder » (panneau de traits en direct).

## Contexte

La charte imposait **Data Dragon** comme source des données de jeu (units, traits,
items, augments), sans clé, mise en cache dans MySQL.

À l'implémentation du sync, constat que **Data Dragon pour TFT est trop pauvre** :

- `tft-champion.json` ne contient **aucune liaison unit → trait** (champ `traits` absent).
- Aucune donnée de **seuils d'activation** des traits (2/4/6…).
- Les images de champions sont des **splash arts**, pas d'icônes carrées exploitables
  (icône carrée seulement via sprite sheet à découper).

Or le builder a besoin de : mapping unit→trait, seuils, et icônes carrées, pour afficher
le **panneau de synergies en direct** (fonction principale). Data Dragon ne les fournit pas.

**CommunityDragon** (`raw.communitydragon.org`) expose les données TFT **complètes**,
**gratuites**, **sans clé**, **statiques** — même nature que Data Dragon, juste plus riche.

## Décision

**CommunityDragon remplace Data Dragon** comme source des données de jeu TFT. Toutes les
autres règles de la charte restent inchangées : cache en MySQL via job de sync, images sur
disque (`image_path`), upsert sur l'identifiant canonique, non-commercial, conformité Riot,
aucune clé.

### Endpoints

- **Heartbeat version** (check quotidien, ~74 octets) :
  `https://raw.communitydragon.org/latest/content-metadata.json`
  → `{ "version": "16.13.7915903+branch..." }`. Sert de marqueur de version
  (remplace `versions.json` de ddragon dans l'algo de l'ADR 0001).
- **Données TFT** (~10 Mo) :
  `https://raw.communitydragon.org/latest/cdragon/tft/en_us.json`
  → clés top-level `items`, `setData[]`, `sets`. Chaque `setData` a `number`, `mutator`
  (ex. `TFTSet17`), `name`, `champions[]`, `traits[]`, `items[]`, `augments[]`.
- **Icônes** : chemin `ASSETS/....tex` → **minuscules** + `.tex`→`.png`, préfixé
  `https://raw.communitydragon.org/latest/game/`. Le service convertit en `image/png`
  à la volée. Ex. `tileIcon` d'un champion → icône carrée téléchargeable.

### Mapping vers le schéma (aucune migration nécessaire)

- La colonne **`ddragon_id`** conserve son nom mais stocke l'**`apiName` canonique Riot**
  (ex. `TFT17_Xayah`) — identique que la source soit ddragon ou cdragon. Les identifiants
  d'URL de l'ADR 0002 restent donc valides.
- `unit` ← `setData[n].champions` : `apiName`, `name`, `cost`, image ← `tileIcon`.
- `trait` ← `setData[n].traits` : `apiName`, `name`, image ← `icon`.
- `unit_trait` ← champion.`traits` (liste de **noms** de traits) → résolus vers `trait` par
  `name` au sein du même Set.
- `item` ← `setData[n].items` (ou `items` racine) : `apiName`, `name`, image ← `icon`.
- `augment` ← `setData[n].augments` : `apiName`, `name`, image ← `icon`.
- **Set courant** = plus grand `number` présent dans `setData`. `set_label` = `"Set {n}"`,
  `game_version.ddragon_version` = champ `version` de `content-metadata.json`.
- Les **seuils de traits** (`trait.effects[].minUnits/maxUnits/style`) : non stockés en base
  pour l'instant (hors périmètre du schéma actuel) ; le front les lira au besoin. À
  reconsidérer si le builder exige les seuils côté serveur.

## Conséquences

**Positif**
- Le panneau de traits du builder devient possible (liaisons + seuils + icônes carrées).
- Toujours gratuit, sans clé, statique, cache MySQL — esprit de la charte préservé.
- Une **seule** source (le heartbeat et les données viennent de cdragon) : plus simple que
  d'associer ddragon (versions) + cdragon (données).

**Négatif / à surveiller**
- CommunityDragon est **communautaire** (pas officiel Riot) : dépendance à sa disponibilité
  et à la stabilité de son schéma JSON. Prévoir une gestion d'erreur robuste dans le sync.
- `latest` suit le patch live ; pas de pinning de version fin (acceptable, mono-instance).
- Le nom de colonne `ddragon_id` devient légèrement trompeur (contenu = apiName Riot).
  Conservé pour éviter une migration ; documenté ici.

## Alternatives écartées

- **Data Dragon seul** : ne fournit ni liaisons trait, ni seuils, ni icônes carrées →
  builder amputé de sa fonction principale. Rejeté.
- **ddragon + saisie manuelle** des liaisons/seuils : contraire au principe « jamais à la
  main », lourd à répéter chaque Set. Rejeté.
- **API Riot à clé** : interdite en phase 1, et ne fournit pas non plus les données statiques
  de Set. Hors sujet.
