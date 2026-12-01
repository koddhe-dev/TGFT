import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { Role, UserRow } from '../../core/models';

/** Admin-only screen: list members, change their roles, and block/unblock access (migration 0012). */
@Component({
  selector: 'app-admin-users',
  imports: [DatePipe],
  templateUrl: './admin-users.html',
  styleUrl: './admin-users.scss',
})
export class AdminUsers {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  protected readonly roles: Role[] = ['Membre', 'Contributeur', 'Admin'];
  protected readonly users = signal<UserRow[]>([]);
  protected readonly error = signal<string | null>(null);

  /** The signed-in Admin's own id — used to hide the block button on their own row. */
  protected readonly selfId = this.auth.user()?.id ?? null;

  constructor() {
    void this.reload();
  }

  private async reload(): Promise<void> {
    try {
      const list = await firstValueFrom(
        this.http.get<UserRow[]>('/api/users', { withCredentials: true }),
      );
      this.users.set(list);
    } catch {
      this.error.set('Impossible de charger les utilisateurs.');
    }
  }

  protected async changeRole(user: UserRow, event: Event): Promise<void> {
    const role = (event.target as HTMLSelectElement).value as Role;
    this.error.set(null);
    try {
      await firstValueFrom(
        this.http.patch(`/api/users/${user.id}/role`, { role }, { withCredentials: true }),
      );
      this.users.update((list) => list.map((u) => (u.id === user.id ? { ...u, role } : u)));
    } catch {
      this.error.set(`Échec du changement de rôle pour ${user.username}.`);
      await this.reload();
    }
  }

  protected async toggleBlocked(user: UserRow): Promise<void> {
    const blocked = !user.isBlocked;
    this.error.set(null);
    try {
      await firstValueFrom(
        this.http.patch(`/api/users/${user.id}/blocked`, { blocked }, { withCredentials: true }),
      );
      this.users.update((list) => list.map((u) => (u.id === user.id ? { ...u, isBlocked: blocked } : u)));
    } catch {
      this.error.set(`Échec du blocage pour ${user.username}.`);
      await this.reload();
    }
  }
}
