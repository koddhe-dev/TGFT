import { Component, inject, signal } from '@angular/core';
import { BuilderStore, TraitCount } from './builder-store';
import { MAX_ITEMS_PER_UNIT, MAX_STAR } from '../board/board.model';
import { Board, BoardHover } from '../board/board';
import { Pool } from '../board/pool';

interface Tip {
  title: string;
  subtitle?: string;
  body?: string;
  x: number;
  y: number;
}

/**
 * Team Builder page (ADR 0002): shared unit pool + hex board + live traits panel, with item and
 * augment editing. The board/pool are the reusable components ({@link Board}, {@link Pool}); this
 * page adds the augments strip, the selected-unit detail, the synergies panel and hover tooltips.
 */
@Component({
  selector: 'app-builder-page',
  imports: [Board, Pool],
  providers: [BuilderStore],
  templateUrl: './builder-page.html',
  styleUrl: './builder-page.scss',
})
export class BuilderPage {
  protected readonly store = inject(BuilderStore);
  protected readonly starLevels = Array.from({ length: MAX_STAR }, (_, i) => i + 1);
  protected readonly itemSlots = Array.from({ length: MAX_ITEMS_PER_UNIT }, (_, i) => i);

  constructor() {
    this.store.load();
  }

  protected img(path?: string | null): string {
    return path ? `/images/${path}` : '';
  }

  // --- hover tooltips (champion spell / trait effect) ---------------------------
  protected readonly tip = signal<Tip | null>(null);

  private place(ev: MouseEvent, tip: Omit<Tip, 'x' | 'y'>): void {
    if (!tip.subtitle && !tip.body) {
      this.tip.set(null);
      return;
    }
    const x = Math.min(ev.clientX + 16, window.innerWidth - 340);
    const y = Math.min(ev.clientY + 16, window.innerHeight - 180);
    this.tip.set({ ...tip, x: Math.max(12, x), y: Math.max(12, y) });
  }

  /** Board + pool emit hover events; undefined entity means "leave". */
  protected onHover(h: BoardHover): void {
    if (!h.entity) {
      this.tip.set(null);
      return;
    }
    this.place(h.event, {
      title: h.entity.name,
      subtitle: h.entity.abilityName ?? undefined,
      body: h.entity.abilityDesc ?? undefined,
    });
  }

  protected showTraitTip(ev: MouseEvent, t: TraitCount): void {
    const tr = this.store.data()?.traits.find((x) => x.name === t.name);
    this.place(ev, { title: t.name, body: tr?.description ?? undefined });
  }

  protected moveTip(ev: MouseEvent): void {
    const cur = this.tip();
    if (cur) this.place(ev, cur);
  }

  protected hideTip(): void {
    this.tip.set(null);
  }
}
