import { Component, input, output } from '@angular/core';
import { Board, BoardHover } from './board';
import { BoardStore } from './board-store';

/**
 * Two boards shown face to face, read-only. Shared by the solo reveal and the 1v1 reveal/debate
 * phases (Prompt n°2). Hover events bubble up so the host can render a single tooltip overlay.
 */
@Component({
  selector: 'app-face-off',
  imports: [Board],
  templateUrl: './face-off.html',
  styleUrl: './face-off.scss',
})
export class FaceOff {
  readonly mine = input.required<BoardStore>();
  readonly opponent = input.required<BoardStore>();
  readonly mineLabel = input('Mon board');
  readonly opponentLabel = input('Adversaire');
  /**
   * 'side' = two boards left/right. 'combat' = stacked like a real fight: opponent on top, flipped,
   * so the front lines meet in the middle and the back lines sit at the extremes.
   */
  readonly orientation = input<'side' | 'combat'>('side');

  readonly hover = output<BoardHover>();
}
