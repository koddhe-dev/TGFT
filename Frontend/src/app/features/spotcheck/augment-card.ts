import { Component, input } from '@angular/core';
import { SpotcheckAugment } from './spotcheck.models';
import { imageUrl } from '../../core/image-url';

/**
 * An augment rendered as a TFT choice card (ADR 0011 §6): square icon + name + effect text, with the
 * frame tinted by rarity (1 silver, 2 gold, 3 prismatic). Presentational only — no win rate anywhere
 * (charter §11). `selectable`/`selected` drive the play-screen pick state.
 */
@Component({
  selector: 'app-augment-card',
  template: `
    <article
      class="aug-card"
      [attr.data-rarity]="augment().rarity ?? 0"
      [class.selectable]="selectable()"
      [class.selected]="selected()">
      <div class="aug-icon">
        @if (augment().imagePath) {
          <img [src]="img(augment().imagePath)" [alt]="augment().name" />
        } @else {
          <span class="aug-noicon">⬢</span>
        }
      </div>
      <div class="aug-body">
        <h4 class="aug-name">{{ augment().name }}</h4>
        @if (augment().effectText) {
          <p class="aug-effect">{{ augment().effectText }}</p>
        } @else {
          <p class="aug-effect muted">Effet non disponible.</p>
        }
      </div>
      @if (selected()) { <span class="aug-check" aria-hidden="true">✓</span> }
    </article>
  `,
  styles: [
    `
      .aug-card {
        position: relative;
        display: flex;
        gap: 0.75rem;
        padding: 0.75rem;
        background: var(--panel);
        border: 1px solid var(--line-2);
        border-radius: var(--r);
        border-top: 3px solid var(--line-2);
      }
      /* Rarity tints the top edge — the TFT armory colour language, not a ranking. */
      .aug-card[data-rarity='1'] { border-top-color: #b7c4cc; }
      .aug-card[data-rarity='2'] { border-top-color: var(--gold); }
      .aug-card[data-rarity='3'] { border-top-color: #c661ff; }

      .aug-card.selectable { cursor: pointer; transition: border-color 0.15s, transform 0.08s; }
      .aug-card.selectable:hover { border-color: var(--gold-line); }
      .aug-card.selectable:active { transform: translateY(1px); }
      .aug-card.selected { box-shadow: var(--glow-gold); border-color: var(--gold); }

      .aug-icon {
        flex: 0 0 auto;
        width: 52px;
        height: 52px;
        border-radius: var(--r-sm);
        overflow: hidden;
        background: var(--panel-2);
        display: grid;
        place-items: center;
      }
      .aug-icon img { width: 100%; height: 100%; object-fit: cover; }
      .aug-noicon { color: var(--muted); font-size: 1.4rem; }

      .aug-body { min-width: 0; }
      .aug-name {
        font-family: var(--font-display);
        font-size: 0.95rem;
        margin: 0 0 0.15rem;
      }
      .aug-effect { font-size: 0.82rem; color: var(--text-dim); margin: 0; }
      .aug-effect.muted { color: var(--muted); font-style: italic; }

      .aug-check {
        position: absolute;
        top: 0.5rem;
        right: 0.6rem;
        color: var(--gold-bright);
        font-weight: 700;
      }
    `,
  ],
})
export class AugmentCard {
  readonly augment = input.required<SpotcheckAugment>();
  readonly selectable = input(false);
  readonly selected = input(false);
  protected readonly img = imageUrl;
}
