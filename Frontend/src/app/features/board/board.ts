import { Component, computed, input, output, signal } from '@angular/core';
import { BoardStore } from './board-store';
import { BOARD_COLS, BOARD_ROWS } from './board.model';
import { GameEntity } from '../../core/models';

/** What a viewer of the board may do. */
export type BoardMode = 'full' | 'move-only' | 'view';

/** Marker used to carry a champion from the pool to a board hex via native drag-and-drop. */
export const POOL_UNIT_DND = 'application/x-pool-unit';

/** Payload for hover tooltips handled by the parent (one tooltip overlay can serve two boards). */
export interface BoardHover {
  event: MouseEvent;
  entity: GameEntity | undefined;
}

/**
 * Reusable hex board (extracted from the builder). Renders a {@link BoardStore} and edits it
 * in place. `mode` gates interaction:
 *  - full: place / remove (dbl-click or drag-out) / move / star / attach items
 *  - move-only: only drag to move/swap and focus a unit (1v1 scouting)
 *  - view: read-only (reveal / face-to-face)
 */
@Component({
  selector: 'app-board',
  imports: [],
  templateUrl: './board.html',
  styleUrl: './board.scss',
})
export class Board {
  readonly store = input.required<BoardStore>();
  readonly mode = input<BoardMode>('full');
  /** 180° mirror (rows + columns reversed) with icons upright — combat orientation. */
  readonly flip = input(false);
  /**
   * Flip which rows carry the half-hex honeycomb offset. Used for the board stacked on top in the
   * combat view so the two boards form one continuous honeycomb (interlocking zigzag at the seam).
   */
  readonly invertOffset = input(false);
  /** Strip the panel chrome (padding/border/background) so several boards can form one field. */
  readonly bare = input(false);

  readonly hover = output<BoardHover>();

  // Iteration order only; `pos` and interactions use the real coordinates.
  protected readonly rows = computed(() => (this.flip() ? [...BOARD_ROWS].reverse() : [...BOARD_ROWS]));
  protected readonly cols = computed(() => (this.flip() ? [...BOARD_COLS].reverse() : [...BOARD_COLS]));

  /** Whether row <paramref>r</paramref> gets the half-hex offset (XOR with invertOffset). */
  protected isOffset(r: number): boolean {
    return (r % 2 === 0) !== this.invertOffset();
  }

  /** Hex position currently being dragged, or null. */
  protected readonly dragFrom = signal<string | null>(null);
  private droppedOnHex = false;

  protected img(path?: string | null): string {
    return path ? `/images/${path}` : '';
  }

  protected get canDrag(): boolean {
    return this.mode() !== 'view';
  }
  protected get canEdit(): boolean {
    return this.mode() === 'full';
  }

  protected onHexClick(pos: string, filled: boolean): void {
    if (this.mode() === 'view') return;
    if (filled) this.store().focusOrAttach(pos);
    else if (this.canEdit) this.store().placeAt(pos);
  }

  protected onHexDblClick(pos: string): void {
    if (this.canEdit) this.store().removeAt(pos);
  }

  protected onStar(pos: string, ev: Event): void {
    ev.stopPropagation();
    if (this.canEdit) this.store().cycleStar(pos);
  }

  protected onDragStart(pos: string, ev: DragEvent): void {
    this.dragFrom.set(pos);
    this.droppedOnHex = false;
    if (ev.dataTransfer) {
      ev.dataTransfer.effectAllowed = 'move';
      ev.dataTransfer.setData('text/plain', pos);
    }
  }

  protected onDrop(pos: string, ev: DragEvent): void {
    ev.preventDefault();
    this.droppedOnHex = true;
    const from = this.dragFrom();
    if (from) {
      this.store().movePlacement(from, pos);
      return; // dragFrom is cleared in onDragEnd, which always fires after drop.
    }
    // Dropped a champion dragged from the pool onto this hex.
    const ddragonId = ev.dataTransfer?.getData(POOL_UNIT_DND);
    if (ddragonId && this.canEdit) this.store().placeUnitAt(pos, ddragonId);
  }

  /** Dropped outside any hex: remove the unit (full mode only). */
  protected onDragEnd(): void {
    const from = this.dragFrom();
    if (from && !this.droppedOnHex && this.canEdit) this.store().removeAt(from);
    this.dragFrom.set(null);
  }

  protected emitHover(event: MouseEvent, entity: GameEntity | undefined): void {
    this.hover.emit({ event, entity });
  }
}
