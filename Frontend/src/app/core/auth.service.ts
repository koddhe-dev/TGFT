import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { CurrentUser, Role } from './models';

/** Rank for hierarchical role checks (Admin > Contributeur > Membre). */
const RANK: Record<Role, number> = { Membre: 0, Contributeur: 1, Admin: 2 };

/**
 * Holds the signed-in user and drives the Discord login/logout flow (see Prompt n°1).
 * The session lives in an httpOnly cookie, so requests just need credentials; the front
 * never sees the token. `/api/auth/me` is fetched once and cached.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  readonly user = signal<CurrentUser | null>(null);
  /** True once the initial /me probe has resolved (avoids UI flicker before auth state is known). */
  readonly loaded = signal(false);

  readonly isAuthenticated = computed(() => this.user() !== null);
  readonly isAdmin = computed(() => this.user()?.role === 'Admin');

  private meRequest?: Promise<CurrentUser | null>;

  /** Resolve the current user once, caching the probe. Used by guards and the shell. */
  ensureLoaded(): Promise<CurrentUser | null> {
    return (this.meRequest ??= this.fetchMe());
  }

  hasRole(min: Role): boolean {
    const u = this.user();
    return u ? RANK[u.role] >= RANK[min] : false;
  }

  /** Full-page redirect into the Discord OAuth2 flow. */
  login(): void {
    window.location.href = '/api/auth/login';
  }

  async logout(): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/logout', {}, { withCredentials: true }));
    this.user.set(null);
    this.meRequest = Promise.resolve(null);
  }

  private async fetchMe(): Promise<CurrentUser | null> {
    try {
      const u = await firstValueFrom(
        this.http.get<CurrentUser>('/api/auth/me', { withCredentials: true }),
      );
      this.user.set(u);
      return u;
    } catch {
      this.user.set(null);
      return null;
    } finally {
      this.loaded.set(true);
    }
  }
}
