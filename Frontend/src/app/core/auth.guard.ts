import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Requires a signed-in user; otherwise redirects to the login landing. */
export const authGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = await auth.ensureLoaded();
  return user ? true : router.createUrlTree(['/login']);
};

/** Requires an Admin; members are sent back to the builder. */
export const adminGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.ensureLoaded();
  return auth.isAdmin() ? true : router.createUrlTree(['/builder']);
};

/** Requires Contributeur or Admin (comps editing); others go to the comps tierlist. */
export const contributorGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.ensureLoaded();
  return auth.hasRole('Contributeur') ? true : router.createUrlTree(['/comps']);
};
