# ADR 0002 — État du builder encodé dans l'URL (permalink partageable)

- **Statut** : Accepté
- **Date** : 2026-07-05
- **Lié à** : ADR 0001 (sync Data Dragon), feature « Team Builder » (feature 1).

## Contexte

La première fonctionnalité est un **Team Builder** (plateau hexagonal type
`tactics.tools/team-builder`) : placer des units, star level, items, augments,
avec panneau de traits actifs en direct.

Besoin exprimé : **partager une compo précise via un simple lien**. Ex.
« Xayah en A1 avec Guinsoo + Nunu en D3 » doit produire **une URL unique et
déterministe**, identique quel que soit l'auteur, et le site doit savoir
**reconstruire le board depuis l'URL**.

## Décision

**L'état complet du board est encodé dans l'URL** (pattern « URL as state » /
permalink). Le board est une **fonction pure de l'URL** : aucune persistance ni
authentification requise pour partager. La sauvegarde en base (`comp`, charte) sera
une couche **au-dessus**, ajoutée plus tard (« save = persister cette URL »).

### Contraintes d'encodage (non négociables)

1. **Identifiants canoniques Riot** (`ddragon_id`, ex. `TFT17_Xayah`), **jamais** les
   clés primaires MySQL locales. Les PK varient d'une instance/sync à l'autre ; une URL
   doit rester portable entre personnes et entre instances TGFT.
2. **Token de version/Set** en tête d'URL : n° de Set (mapping du `game_version`) **+**
   numéro de version du **schéma d'encodage** (`v1`). Permet de décoder sans ambiguïté
   après un changement de Set et de faire évoluer le format sans casser les vieux liens.
3. **Compacité** : rester sous ~2000 caractères (limite URL sûre). Codes courts ;
   bascule vers base64url d'un blob compact si la forme lisible dépasse.

### Schéma v1 (proposé)

Forme lisible (phase de dev, debug facile) :

```
/builder?b=<set>.<schema>~<unit>[~<unit>...]
unit = <DdragonName>@<Pos>[*<star>][+<item>[+<item>...]]
```

Exemple : `?b=17.1~Xayah@A1*2+guinsoo+bt~Nunu@D3`
- `17.1` = Set 17, schéma v1.
- `Xayah@A1*2+guinsoo+bt` = Xayah case A1, 2 étoiles, items Guinsoo + Bloodthirster.
- `Nunu@D3` = Nunu case D3, 1 étoile, sans item.

Augments : segment dédié, ex. `&a=<aug1>,<aug2>,<aug3>`.

- **Positions** : plateau 7 colonnes (A–G) × 4 rangées (1–4) = 28 hexs. `A1` = colonne A,
  rangée 1.
- **Noms d'items/units** : forme courte dérivée du `ddragon_id` (préfixe `TFT<n>_` retiré,
  alias courts pour items fréquents). Table d'alias maintenue côté front, régénérable
  depuis les données ddragon.
- **Décodeur** : rejette proprement un token de Set/schéma inconnu (message « lien d'un
  autre Set / version non supportée ») plutôt que de produire un board faux.

## Interactions du plateau

Gestes sur le board (composant `builder-page`, muté via `BuilderStore`) :

- **Placer** : sélectionner une unité dans le pool, cliquer une case vide.
- **Focus / attacher item** : cliquer une unité placée la met en focus (panneau détail) ;
  si un item est sélectionné, il est attaché au lieu de focus.
- **Déplacer / échanger** : glisser une unité placée sur une autre case (vide = déplacement,
  occupée = échange).
- **Retirer** : **glisser l'unité hors du plateau** (lâcher sur une zone non-hex) la retire ;
  double-clic sur la case, ou bouton « retirer » du panneau détail, font de même.
- **Étoiles** : clic sur les étoiles (cycle) ou boutons du panneau détail.

Toute mutation ré-encode l'URL (`syncUrl`) : l'état reste une fonction pure de l'URL.

Détail du drag-out : un drapeau transitoire (`droppedOnHex`) distingue un lâcher sur une
case (déplacement/échange) d'un lâcher hors plateau (retrait), plus fiable que `dropEffect`
selon les navigateurs.

## Conséquences

**Positif**
- Partage instantané sans compte, sans DB, sans backend pour la lecture seule.
- Déterministe et reproductible ; idéal pour échanger des compos exactes.
- Fonctionne entre instances grâce aux ids canoniques.
- La persistance (`comp`) se greffe proprement plus tard sans refonte.

**Négatif / à surveiller**
- L'URL dépend de la stabilité des `ddragon_id` Riot (généralement stables intra-Set).
- Les alias courts d'items doivent être générés/maintenus depuis ddragon (pas à la main).
- Migration de schéma : tout changement de format = nouveau numéro (`v2`) + décodeur
  rétro-compatible pour les liens `v1`.
- Longueur : boards complets (augments + items partout) à tester contre la limite ~2000 ;
  prévoir la bascule base64url si besoin.

## Alternatives écartées

- **ID de compo en base + URL courte** (`/c/AB12`) : nécessite DB + écriture pour partager,
  casse le « sans compte / sans backend », non portable entre instances → rejeté pour la v1
  (reste possible en complément plus tard via la couche `comp`).
- **State uniquement en mémoire / localStorage** : non partageable → hors sujet.
- **PK MySQL dans l'URL** : non portable, non déterministe entre instances → rejeté.
