import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { AuthService } from '../../core/auth.service';

/** Landing shown to signed-out users: Discord login. Shows a notice when access was refused. */
@Component({
  selector: 'app-login-page',
  imports: [],
  templateUrl: './login-page.html',
  styleUrl: './login-page.scss',
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);

  /** True when the OAuth callback bounced back a blocked user (?error=blocked). */
  protected readonly blocked = signal(this.route.snapshot.queryParamMap.get('error') === 'blocked');

  protected login(): void {
    this.auth.login();
  }
}
