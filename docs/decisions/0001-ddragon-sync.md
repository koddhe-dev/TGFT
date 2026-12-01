# ADR 0001 — Synchronisation des données Data Dragon

- **Statut** : Accepté
- **Date** : 2026-07-05
- **Contexte charte** : §« Données de jeu = Data Dragon, sans clé » ; modèle `game_version`.

## Contexte

Les données de jeu (units, traits, items, augments) proviennent de **Data Dragon**
(fichiers statiques Riot, gratuits, sans clé) et doivent être **mises en cache dans MySQL**.
Data Dragon expose une version par patch via `versions.json`. Les fichiers TFT
(`tft-champion.json`, `tft-trait.json`, `tft-item.json`, `tft-augments.json`) sont
**cumulatifs** : ils contiennent les entrées de tous les Sets, préfixées `TFT<n>_`
(ex. `TFT17_DarkStar`).

Il faut décider **quand** et **comment** rafraîchir ce cache, sans jamais appeler l'API
Riot à clé (réservée phase 2+) et sans écrire les données à la main.

## Décision

### Déclenchement

1. **Cron quotidien à 10h00 (`Europe/Brussels`)** — heure et fuseau paramétrables par
   variables d'environnement (`SYNC_HOUR`, `TZ`).
2. **Une passe au démarrage de l'API** (boot) — évite une base vide entre le lancement
   et le premier tick du cron.
3. Implémentation via un **`BackgroundService` .NET** (`IHostedService` + `PeriodicTimer`).
   Pas de dépendance planificateur lourde (Quartz/Coravel) pour un seul job quotidien.
4. Un **verrou** (mutex applicatif) empêche deux syncs concurrents (chevauchement
   boot + cron).

### Algorithme de sync

1. `GET https://ddragon.leagueoflegends.com/api/versions.json` → première entrée = dernière
   version (ex. `16.13.1`).
2. Comparer à la `game_version` marquée `is_current` en base.
   - **Identique** → arrêt immédiat (cas nominal, ~1 requête triviale par jour).
   - **Différente** → poursuivre.
3. Télécharger les 4 fichiers TFT pour la nouvelle version.
4. Déterminer le **Set courant** par heuristique : préfixe `TFT<n>_` de numéro le plus
   élevé présent dans les fichiers. Filtrer les entrées sur ce préfixe.
5. **Nouveau patch, même Set** → upsert des `unit`/`trait`/`item`/`augment` sur la
   `game_version` courante.
6. **Nouveau Set** (préfixe `TFT<n>_` supérieur au Set courant) → **insérer une nouvelle
   ligne `game_version`** (`ddragon_version`, `set_label`, `is_current = true`,
   `synced_at`) ; basculer l'ancienne à `is_current = false`. Les anciennes compos restent
   liées à leur `game_version_id` et **demeurent valides**.
7. **Upsert sur `ddragon_id`** pour chaque entité (jamais d'écriture manuelle). `unit_trait`
   reconstruit depuis les données.
8. Télécharger les **images manquantes** sur le volume disque ; ne stocker que
   `image_path` en base (pas de blob).

## Conséquences

**Positif**
- Check quotidien quasi gratuit (1 GET sur `versions.json`, gros téléchargement uniquement
  les jours de patch).
- Aucune clé Riot, conforme charte.
- Historique des Sets préservé ; compos anciennes non cassées.
- Zéro dépendance externe de planification.

**Négatif / à surveiller**
- ddragon ne fournit **pas** le numéro de Set TFT, seulement le numéro de patch LoL
  (16.x, 17.x…) → dépendance à l'heuristique de préfixe `TFT<n>_`. À revoir si Riot change
  le nommage.
- Décalage possible : un patch peut sortir sans que le cron ait tourné → couvert par la
  passe au boot et par le tick du lendemain. Un endpoint admin `POST /sync` manuel pourra
  être ajouté plus tard si besoin d'immédiateté (hors périmètre de cet ADR).
- Clé JSON exacte des augments (`tft-augments.json`) à confirmer selon la version avant
  d'implémenter le parsing.

## Alternatives écartées

- **Sync au démarrage uniquement** : base figée entre deux redéploiements → rejeté.
- **Webhook / push Riot** : inexistant pour Data Dragon → impossible.
- **Planificateur externe (Quartz/Coravel)** : surdimensionné pour un job quotidien → rejeté.
- **API Riot à clé** : interdite en phase 1 par la charte → hors sujet.
