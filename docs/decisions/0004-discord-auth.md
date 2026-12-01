# ADR 0004 — Authentification Discord (OAuth2 web + session JWT en cookie)

- **Statut** : Accepté
- **Date** : 2026-07-06
- **Lié à** : feature « Auth » (Prompt n°1), prérequis du mini-jeu 1v1 (Prompt n°2).

## Contexte

L'app est un îlot **mono-tenant** (une instance = un groupe = un serveur Discord). Il faut
identifier les membres pour attribuer des rôles et, plus tard, faire du compétitif 1v1. La
charte prévoit une auth Discord ; le **bot n'intervient pas** dans l'auth.

## Décision

**OAuth2 Discord web classique** (redirect URI), scope `identify`. Aucune auth via le bot, aucun
refresh-token persisté (un nouveau `/api/auth/login` suffit à se reconnecter).

- **Session applicative = JWT signé (HS256)** posé dans un **cookie httpOnly** `SameSite=Lax`
  (`Secure` calé sur le schéma de la requête : automatiquement actif derrière HTTPS en prod,
  inactif en HTTP local). Le JWT porte `sub` (user id local) + `role` + `name`. Clé dérivée de
  `AUTH_JWT_SECRET` (SHA-256 → 256 bits, donc tout secret est valide).
- **Premier utilisateur connecté = `Admin`**, tous les suivants = `Membre`. Aucune promotion
  automatique ensuite ; un Admin promeut/rétrograde manuellement (`Membre`/`Contributeur`/`Admin`).
- **Rôles hiérarchiques** exposés en **policies réutilisables** : `RequireMember`,
  `RequireContributor`, `RequireAdmin` (`Admin` > `Contributeur` > `Membre`), à réutiliser via
  `[Authorize(Policy = …)]` sur les futures features.
- **Config par variables d'environnement** (mono-tenant, aucun secret dans le repo) :
  `DISCORD_CLIENT_ID`, `DISCORD_CLIENT_SECRET`, `DISCORD_REDIRECT_URI`, `AUTH_JWT_SECRET`.

### Endpoints

- `GET /api/auth/login` → redirection Discord (state anti-CSRF en cookie court).
- `GET /api/auth/callback` → vérifie le state, upsert user, émet la session, redirige vers la SPA.
- `POST /api/auth/logout` → efface le cookie.
- `GET /api/auth/me` → user courant (`id, username, avatarUrl, role`) ou 401.
- `GET /api/users` (Admin) · `PATCH /api/users/{id}/role` (Admin) · `PATCH /api/users/{id}/blocked` (Admin).
- `POST /admin/sync` désormais **Admin only**.

## Amendement (2026-07-08) — mise en ligne : retrait du bypass dev + blocage utilisateur

À la mise en production, deux changements de contrôle d'accès :

- **Retrait du dev-login.** Le flag `DEV_AUTH_BYPASS`, l'endpoint `POST /api/auth/dev-login`,
  `GET /api/auth/config`, le use case `DevLogin` et le bouton front associé sont **supprimés**.
  L'authentification passe **toujours** par Discord — plus aucune surface de bypass en prod.
- **Blocage utilisateur** (`user.is_blocked`, migration `0012_user_blocked.sql`). Un Admin peut
  bloquer/débloquer un compte via `PATCH /api/users/{id}/blocked`. Un user bloqué est :
  1. **refusé au login** — `LoginWithDiscord` lève `UserBlockedException`, le callback redirige vers
     `/login?error=blocked` (l'upsert ne réinitialise jamais le flag, donc se reconnecter ne débloque
     pas) ;
  2. **coupé en session** — `OnTokenValidated` (JWT) relit `is_blocked` et **échoue** l'auth à la
     requête suivante, ce qui rend le blocage effectif sans attendre l'expiration du cookie (30 j).

  Un Admin **ne peut pas se bloquer lui-même** (garde côté API) pour ne pas verrouiller
  l'administration du groupe.

## Placement Clean Architecture

- **Domain** : `User`, `Role` (enum hiérarchique).
- **Application** : ports `IUserRepository`, `IDiscordOAuthClient` ; DTOs ; use cases
  `LoginWithDiscord`, `ChangeUserRole` (voir amendement : `DevLogin` retiré, `UserBlockedException` ajouté).
- **Infrastructure** : `UserRepository` (Dapper, upsert par `discord_id`), `DiscordOAuthClient`
  (HttpClient), migration DbUp `0005_user_avatar` (colonne `avatar` ; `role` + index `discord_id`
  existaient déjà).
- **Api** : `AuthController`, `UsersController`, `SessionTokenService` (JWT + cookie),
  `AuthPolicies` (policies + lecture des claims).
- **Front** : `AuthService` (signals + cache `/me`), `authGuard`/`adminGuard`, `LoginPage`,
  `AdminUsers`, en-tête (user/avatar/logout).

## Conséquences

**Positif**
- Login sans backend d'état de session (JWT auto-porté), simple à héberger.
- Policies hiérarchiques prêtes pour toutes les features suivantes.
- Bypass dev = itération locale sans app Discord.

**Négatif / à surveiller**
- JWT en cookie non révocable avant expiration (30 j) ; acceptable pour un petit groupe privé.
- `Secure` dépend du schéma : la prod **doit** être servie en HTTPS pour que le cookie soit
  marqué `Secure`. Derrière un proxy TLS, prévoir les Forwarded Headers si `Request.IsHttps`
  n'est pas propagé.
- Pas de garde anti-« dernier Admin rétrogradé » (hors périmètre) : un Admin peut se retirer le rôle.

## Alternatives écartées

- **Auth via le bot Discord** : couplage inutile, le web OAuth2 suffit → rejeté.
- **Cookie de session serveur (stateful)** : nécessiterait un store de session, contraire à la
  simplicité mono-instance → rejeté au profit du JWT auto-porté.
- **Refresh-token Discord persistant** : superflu, une reconnexion suffit → hors périmètre.
