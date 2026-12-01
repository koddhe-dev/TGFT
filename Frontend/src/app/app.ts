import { Component, inject, signal } from '@angular/core';
import { Router, RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from './core/auth.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  // Mono-tenant: the group name is instance config. Placeholder until exposed by the API.
  protected readonly groupName = signal('TGFT');
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  constructor() {
    // Probe the session once so the header reflects auth state on first paint.
    void this.auth.ensureLoaded();
  }

  protected async logout(): Promise<void> {
    await this.auth.logout();
    await this.router.navigate(['/login']);
  }
}
