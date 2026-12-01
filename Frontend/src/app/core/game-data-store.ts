import { Injectable, computed, inject, signal } from '@angular/core';
import { GameDataService } from './game-data.service';
import { GameData, GameEntity } from './models';

/**
 * Loads the current-set game data once and exposes lookup maps. Shared by every board (builder,
 * solo trainer, 1v1) so the fetch and the id→entity indexes are built a single time (root singleton).
 */
@Injectable({ providedIn: 'root' })
export class GameDataStore {
  private readonly gameDataService = inject(GameDataService);

  readonly data = signal<GameData | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  private loaded = false;
  private resolveReady?: (data: GameData | null) => void;
  private readyPromise?: Promise<GameData | null>;

  readonly unitsById = computed(() => new Map(this.data()?.units.map((u) => [u.ddragonId, u]) ?? []));
  readonly itemsById = computed(() => new Map(this.data()?.items.map((i) => [i.ddragonId, i]) ?? []));
  readonly augmentsById = computed(() => new Map(this.data()?.augments.map((a) => [a.ddragonId, a]) ?? []));
  readonly traitsByName = computed(() => new Map(this.data()?.traits.map((t) => [t.name, t]) ?? []));

  /** Idempotent: fetches once even if called by several boards. */
  load(): void {
    if (this.loaded) return;
    this.loaded = true;
    this.gameDataService.getCurrent().subscribe({
      next: (d) => {
        this.loading.set(false);
        if (!d) {
          this.error.set(
            'Données de jeu pas encore disponibles (synchronisation en cours). Réessayez dans un instant.',
          );
          this.resolveReady?.(null);
          return;
        }
        this.data.set(d);
        this.resolveReady?.(d);
      },
      error: () => {
        this.error.set("Impossible de charger les données de jeu (l'API répond-elle ?).");
        this.loading.set(false);
        this.resolveReady?.(null);
      },
    });
  }

  /** Resolves once the fetch settles (data or null on error). Lets callers await readiness. */
  ready(): Promise<GameData | null> {
    this.load();
    const d = this.data();
    if (d) return Promise.resolve(d);
    if (!this.loading()) return Promise.resolve(null); // already settled (error / empty)
    return (this.readyPromise ??= new Promise((resolve) => (this.resolveReady = resolve)));
  }

  /** DB id of the current game_version, or 0 if not loaded yet. */
  gameVersionId(): number {
    return this.data()?.gameVersionId ?? 0;
  }

  unit(ddragonId: string): GameEntity | undefined {
    return this.unitsById().get(ddragonId);
  }
  item(ddragonId: string): GameEntity | undefined {
    return this.itemsById().get(ddragonId);
  }
  augment(ddragonId: string): GameEntity | undefined {
    return this.augmentsById().get(ddragonId);
  }

  /** Set number parsed from the label, e.g. "Set 17 - …" -> 17. Guards URL decoding across sets. */
  setNumberFromLabel(): number {
    const label = this.data()?.setLabel ?? '';
    return Number(label.match(/(\d+)/)?.[1] ?? 0);
  }
}
