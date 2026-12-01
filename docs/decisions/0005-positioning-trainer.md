# ADR 0005 — Entraîneur de positioning : modes Solo + 1v1

- **Statut** : Accepté
- **Date** : 2026-07-06
- **Lié à** : ADR 0002 (board + URL), ADR 0004 (auth), feature « positioning trainer » (Prompt n°2).

## Contexte

Deuxième feature : s'entraîner au **positioning / scouting** de late game. **Pas un simulateur** :
aucun combat calculé, aucun score auto, aucun matchmaking, aucun classement. But collaboratif —
comparer des placements et **en débattre** (conforme §11 : théorycraft, pas une recréation de TFT).

Deux modes partageant les mêmes briques que le builder.

## Décision

### Réutilisation (socle partagé)

Le plateau et le positionnement du builder sont **extraits en composants réutilisables** plutôt que
dupliqués :

- `GameDataStore` (root) — charge les données de jeu **une fois**, expose les index id→entité.
- `BoardStore` — logique d'**un** board (placements, étoiles, items, augments, synergies), **sans**
  URL ni persistance. Un composant peut en tenir deux (« moi » / « adversaire »).
- `<app-board>` — grille hexagonale, avec un `mode` : `full` (édition), `move-only` (scouting :
  déplacer seulement) ou `view` (lecture seule).
- `<app-pool>`, `<app-face-off>` (deux boards en vis-à-vis), `<app-hover-tip>`.
- `BuilderStore` devient un `BoardStore` + **sync URL** (ADR 0002 inchangé).
- Codec URL étendu : un **scénario** encode **les deux** boards (`b`/`a` = moi, `eb`/`ea` = adverse).

### Mode Solo (stateless)

Front seul : un joueur édite les **deux** boards sans timer. La situation entière tient dans l'**URL**
(bookmarkable, rejouable). **Aucune sauvegarde serveur, aucune table.** Bouton *Export Discord*
(annexe, non implémentée) consommera l'URL du scénario.

### Mode 1v1 (temps réel)

- **SignalR** (`/hub/duel`), **serveur autoritaire** pour le **timer** et les **phases**. État de
  session **en mémoire** (`DuelSessionManager`, singleton, `ConcurrentDictionary`). **Aucune table.**
- Le serveur **relaie** les boards en **chaînes encodées opaques** (il ne parse pas le contenu).
- **Créer** : Contributeur/Admin (rôle du JWT, ADR 0004). **Rejoindre** : tout membre via **code**
  ou **lien d'invitation** (`?code=`). Exactement **2 joueurs**.
- Phases : `Waiting → Preparation → Scouting (20 s) → Reveal → (Rejouer → Preparation)`.
  Départ/déconnexion d'un joueur → `Cancelled` (l'autre est notifié). Pas de reprise.
- Preparation : boards mutuellement visibles, chacun clique **Prêt**. Dès que les deux sont prêts :
  builds **validés** figés côté serveur, puis Scouting.
- Scouting : compte à rebours autoritaire, **déplacements seuls**, bascule « voir mon board / voir
  l'adversaire » (moves adverses en direct via relais serveur).
- Reveal : verrouillage + vis-à-vis + **débat écrit** (chat relayé) + **vote informel** (indicatif,
  rien de stocké). **Rejouer** d'un commun accord (les deux cliquent) → restaure les builds validés.

### Placement Clean Architecture

- **Solo** : 100 % front + composants partagés ; back **stateless**.
- **1v1** : `DuelHub` (Presentation, thin) délègue tout au `DuelSessionManager` (état + timer). Placé
  en couche Api car intrinsèquement couplé au temps réel (IHubContext) ; **pas** de dépendance SignalR
  dans Application/Domain. Aucun repository/DB.

## Conséquences

**Positif**
- Zéro nouvelle table ; la décision `board_pos` (§4) reste « à confirmer » — rien n'est persisté ici.
- Le builder et les deux modes partagent le même plateau : une correction profite à tous.
- Partage/replay Solo par simple URL, sans compte ni backend.

**Négatif / à surveiller**
- État 1v1 volatile : un redémarrage de l'API annule les parties en cours (acceptable, éphémère).
- WebSocket derrière nginx : le bloc `/hub/` porte les en-têtes `Upgrade` (fait). Derrière un proxy
  TLS, propager le schéma pour les cookies `Secure` (déjà noté ADR 0004).
- Le timer autoritaire suppose une seule instance d'API (mono-tenant : OK ; pas de scale-out prévu).

## Hors périmètre (non fait)

- Bibliothèque de scénarios sauvegardés in-app (le review passe par l'URL) → déclencherait la
  persistance et forcerait `board_pos` ; à traiter seulement si le besoin apparaît.
- Simulation de combat, score, matchmaking, classement. Plus de 2 joueurs, spectateurs, reconnexion
  avancée. Rendu Discord des boards (annexe, découplé, plus tard).
