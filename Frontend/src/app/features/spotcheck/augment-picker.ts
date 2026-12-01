import { Component, computed, inject, input, output, signal } from '@angular/core';
import { GameDataStore } from '../../core/game-data-store';
import { GameEntity } from '../../core/models';
import { imageUrl } from '../../core/image-url';

/**
 * Autocomplete over the current-set augments (create screen, ADR 0011 §6): type to filter by name,
 * click to select. Shows the picked augment's icon + name. Emits the chosen GameEntity (or null when
 * cleared). Rarity is shown as a dot only — never a win rate (charter §11).
 */
@Component({
  selector: 'app-augment-picker',
  template: `
    <div class="picker">
      <label class="picker-label">{{ label() }}</label>

      @if (chosen(); as c) {
        <div class="picked">
          @if (c.imagePath) { <img [src]="img(c.imagePath)" [alt]="c.name" /> }
          <span class="picked-name">{{ c.name }}</span>
          <button type="button" class="picked-clear" (click)="clear()" aria-label="Retirer">✕</button>
        </div>
      } @else {
        <input
          type="text"
          [placeholder]="placeholder()"
          [value]="query()"
          (input)="onQuery($event)"
          (focus)="open.set(true)" />
        @if (open() && matches().length > 0) {
          <ul class="options">
            @for (a of matches(); track a.ddragonId) {
              <li>
                <button type="button" (click)="pick(a)">
                  @if (a.imagePath) { <img [src]="img(a.imagePath)" [alt]="a.name" /> }
                  <span>{{ a.name }}</span>
                  <span class="rarity" [attr.data-rarity]="a.tier ?? 0"></span>
                </button>
              </li>
            }
          </ul>
        }
      }
    </div>
  `,
  styles: [
    `
      .picker { position: relative; display: flex; flex-direction: column; gap: 0.3rem; }
      .picker-label { font-size: 0.78rem; color: var(--muted); font-weight: 600; }
      input { width: 100%; }

      .picked {
        display: flex;
        align-items: center;
        gap: 0.5rem;
        padding: 0.35rem 0.5rem;
        background: var(--panel-2);
        border: 1px solid var(--gold-line);
        border-radius: var(--r-sm);
      }
      .picked img { width: 28px; height: 28px; border-radius: 6px; object-fit: cover; }
      .picked-name { flex: 1; font-size: 0.88rem; }
      .picked-clear { background: none; border: none; color: var(--muted); cursor: pointer; padding: 0.2rem; }
      .picked-clear:hover { color: var(--danger); }

      .options {
        position: absolute;
        z-index: 20;
        top: 100%;
        left: 0;
        right: 0;
        margin: 0.2rem 0 0;
        padding: 0.25rem;
        list-style: none;
        max-height: 240px;
        overflow-y: auto;
        background: var(--panel);
        border: 1px solid var(--line-2);
        border-radius: var(--r-sm);
        box-shadow: var(--shadow);
      }
      .options button {
        display: flex;
        align-items: center;
        gap: 0.5rem;
        width: 100%;
        padding: 0.35rem 0.4rem;
        background: none;
        border: none;
        color: var(--text);
        cursor: pointer;
        border-radius: 6px;
        text-align: left;
      }
      .options button:hover { background: var(--panel-2); }
      .options img { width: 26px; height: 26px; border-radius: 5px; object-fit: cover; }
      .options span:not(.rarity) { flex: 1; font-size: 0.85rem; }
      .rarity { width: 8px; height: 8px; border-radius: 50%; background: var(--line-2); }
      .rarity[data-rarity='1'] { background: #b7c4cc; }
      .rarity[data-rarity='2'] { background: var(--gold); }
      .rarity[data-rarity='3'] { background: #c661ff; }
    `,
  ],
})
export class AugmentPicker {
  private readonly gameData = inject(GameDataStore);

  readonly label = input('Augment');
  readonly placeholder = input('Rechercher un augment…');
  readonly selected = output<GameEntity | null>();

  protected readonly query = signal('');
  protected readonly open = signal(false);
  protected readonly chosen = signal<GameEntity | null>(null);
  protected readonly img = imageUrl;

  /** Top matches by name (case-insensitive), capped so the dropdown stays light. */
  protected readonly matches = computed<GameEntity[]>(() => {
    const q = this.query().trim().toLowerCase();
    const all = this.gameData.data()?.augments ?? [];
    if (!q) return all.slice(0, 8);
    return all.filter((a) => a.name.toLowerCase().includes(q)).slice(0, 12);
  });

  /** Pre-select an augment by ddragonId (edit/reset flows). */
  setById(ddragonId: string | null): void {
    this.chosen.set(ddragonId ? this.gameData.augment(ddragonId) ?? null : null);
  }

  protected onQuery(e: Event): void {
    this.query.set((e.target as HTMLInputElement).value);
    this.open.set(true);
  }

  protected pick(a: GameEntity): void {
    this.chosen.set(a);
    this.query.set('');
    this.open.set(false);
    this.selected.emit(a);
  }

  protected clear(): void {
    this.chosen.set(null);
    this.selected.emit(null);
  }
}
