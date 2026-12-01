import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

/** Shared sub-navigation for the Tier List tab (ADR 0009). Reuses the comps sub-nav styling. */
@Component({
  selector: 'app-tierlists-nav',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="sub-nav">
      <a routerLink="/tierlist/augments" routerLinkActive="active">Augments</a>
      <a routerLink="/tierlist/items" routerLinkActive="active">Items</a>
      <div class="actions"><ng-content /></div>
    </nav>
  `,
  styleUrl: '../comps/comps-nav.scss',
})
export class TierlistsNav {}
