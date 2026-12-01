import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

/** Shared sub-navigation for the three comps views. Action buttons are projected via ng-content. */
@Component({
  selector: 'app-comps-nav',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="sub-nav">
      <a routerLink="/comps" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Tierlist</a>
      <a routerLink="/comps/conditions" routerLinkActive="active">Conditions</a>
      <a routerLink="/comps/early" routerLinkActive="active">Early game</a>
      <div class="actions"><ng-content /></div>
    </nav>
  `,
  styleUrl: './comps-nav.scss',
})
export class CompsNav {}
