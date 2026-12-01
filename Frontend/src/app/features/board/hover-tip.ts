import { Component, computed, input } from '@angular/core';
import { BoardHover } from './board';

interface Tip {
  title: string;
  subtitle?: string;
  body?: string;
  x: number;
  y: number;
}

/**
 * Fixed hover tooltip for a board/pool entity (champion spell, item/trait text). Feed it the latest
 * {@link BoardHover}; it positions itself near the cursor and hides on leave. Shared by solo + 1v1.
 */
@Component({
  selector: 'app-hover-tip',
  imports: [],
  templateUrl: './hover-tip.html',
  styleUrl: './hover-tip.scss',
})
export class HoverTip {
  readonly hover = input<BoardHover | null>(null);

  protected readonly tip = computed<Tip | null>(() => {
    const h = this.hover();
    if (!h || !h.entity) return null;
    const e = h.entity;
    const subtitle = e.abilityName ?? undefined;
    const body = e.abilityDesc ?? e.description ?? undefined;
    if (!subtitle && !body) return null;
    const x = Math.min(h.event.clientX + 16, window.innerWidth - 340);
    const y = Math.min(h.event.clientY + 16, window.innerHeight - 180);
    return { title: e.name, subtitle, body, x: Math.max(12, x), y: Math.max(12, y) };
  });
}
