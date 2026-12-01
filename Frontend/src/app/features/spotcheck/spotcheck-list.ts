import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { AuthService } from '../../core/auth.service';
import { canEdit } from '../comps/comps.models';
import { imageUrl } from '../../core/image-url';
import { SpotcheckService } from './spotcheck.service';
import { SpotcheckListItem, STAGE_LABEL } from './spotcheck.models';

/** Spotcheck landing (ADR 0011): the group's augment-choice situations. Play one, then debate. */
@Component({
  selector: 'app-spotcheck-list',
  imports: [RouterLink],
  template: `
    <section class="sc-list">
      <header class="sc-head">
        <div>
          <p class="eyebrow">Théorycraft</p>
          <h1>Spotcheck — choix d'augments</h1>
          <p class="lede">
            Une situation d'armurerie réelle : choisis ton augment, justifie, puis compare et débats.
            Pas de bonne réponse unique — juste des avis à confronter.
          </p>
        </div>
        @if (canEdit()) {
          <a class="btn btn-gold" routerLink="/spotcheck/new">+ Nouveau spot</a>
        }
      </header>

      @if (error()) {
        <p class="sc-msg error">{{ error() }}</p>
      } @else if (loading()) {
        <p class="sc-msg">Chargement…</p>
      } @else if (spots().length === 0) {
        <p class="sc-msg">Aucun spot pour l'instant.</p>
      } @else {
        <ul class="sc-grid">
          @for (s of spots(); track s.id) {
            <li>
              <a class="sc-card" [routerLink]="['/spotcheck', s.id]">
                <div class="sc-thumb">
                  @if (s.firstImagePath) {
                    <img [src]="img(s.firstImagePath)" [alt]="s.title ?? 'Spot'" />
                  } @else {
                    <span class="sc-noimg">⬢</span>
                  }
                  <span class="sc-stage">{{ stageLabel(s.stage) }}</span>
                  @if (s.played) { <span class="sc-played">Joué ✓</span> }
                </div>
                <div class="sc-info">
                  <h3>{{ s.title || 'Spot sans titre' }}</h3>
                  <p class="sc-meta">
                    {{ s.attemptCount }} avis · {{ s.createdByName || 'anonyme' }}
                  </p>
                </div>
              </a>
            </li>
          }
        </ul>
      }
    </section>
  `,
  styles: [
    `
      .sc-list { max-width: 1100px; margin: 0 auto; padding: 1.5rem; }
      .sc-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 1rem; margin-bottom: 1.5rem; }
      .lede { color: var(--text-dim); max-width: 60ch; }
      .btn { text-decoration: none; white-space: nowrap; }
      .sc-msg { color: var(--muted); padding: 2rem 0; }
      .sc-msg.error { color: var(--danger); }

      .sc-grid {
        list-style: none; margin: 0; padding: 0;
        display: grid; gap: 1rem;
        grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
      }
      .sc-card {
        display: block; color: inherit; text-decoration: none;
        background: var(--panel); border: 1px solid var(--line-2); border-radius: var(--r);
        overflow: hidden; transition: border-color 0.15s, transform 0.08s;
      }
      .sc-card:hover { border-color: var(--gold-line); transform: translateY(-2px); }
      .sc-thumb { position: relative; aspect-ratio: 16 / 10; background: var(--panel-2); display: grid; place-items: center; }
      .sc-thumb img { width: 100%; height: 100%; object-fit: cover; }
      .sc-noimg { color: var(--muted); font-size: 2rem; }
      .sc-stage {
        position: absolute; top: 0.5rem; left: 0.5rem;
        background: rgba(13, 21, 25, 0.85); color: var(--gold);
        font-family: var(--font-display); font-size: 0.72rem; font-weight: 600;
        padding: 0.15rem 0.5rem; border-radius: var(--r-pill);
      }
      .sc-played {
        position: absolute; top: 0.5rem; right: 0.5rem;
        background: var(--ok); color: var(--tier-ink);
        font-size: 0.7rem; font-weight: 700; padding: 0.12rem 0.45rem; border-radius: var(--r-pill);
      }
      .sc-info { padding: 0.75rem; }
      .sc-info h3 { font-size: 0.98rem; margin: 0 0 0.25rem; }
      .sc-meta { color: var(--muted); font-size: 0.8rem; margin: 0; }
    `,
  ],
})
export class SpotcheckList {
  private readonly gameData = inject(GameDataStore);
  private readonly auth = inject(AuthService);
  private readonly svc = inject(SpotcheckService);

  protected readonly spots = signal<SpotcheckListItem[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly canEdit = computed(() => canEdit(this.auth.user()?.role));
  protected readonly img = imageUrl;
  protected readonly stageLabel = (s: keyof typeof STAGE_LABEL) => STAGE_LABEL[s];

  constructor() {
    void this.reload();
  }

  private async reload(): Promise<void> {
    this.loading.set(true);
    try {
      await this.gameData.ready();
      this.spots.set(await this.svc.list(this.gameData.gameVersionId()));
    } catch {
      this.error.set('Impossible de charger les spotchecks.');
    } finally {
      this.loading.set(false);
    }
  }
}
