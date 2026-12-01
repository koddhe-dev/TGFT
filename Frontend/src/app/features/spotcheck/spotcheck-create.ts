import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { GameDataStore } from '../../core/game-data-store';
import { GameEntity } from '../../core/models';
import { imageUrl } from '../../core/image-url';
import { AugmentPicker } from './augment-picker';
import { SpotcheckService } from './spotcheck.service';
import { SpotcheckWrite, Stage, STAGES } from './spotcheck.models';

/** Author flow (ADR 0011 §6): upload the spot image (single board screenshot — units + items at the
 *  moment of choice, not the augment screen), pick the stage, fill 3 augment slots (first choice +
 *  optional reroll), then record the author's own pick + justification. No is_correct. */
@Component({
  selector: 'app-spotcheck-create',
  imports: [RouterLink, AugmentPicker],
  template: `
    <section class="sc-create">
      <a class="back" routerLink="/spotcheck">← Retour</a>
      <p class="eyebrow">Nouveau spot</p>
      <h1>Créer un spotcheck</h1>

      <div class="form card">
        <!-- Image -->
        <div class="field">
          <label>Image du spot <span class="req">*</span></label>
          <p class="hint">
            Une seule image : la <strong>capture d'écran de ton board</strong> au moment du choix —
            unités et items en place. Pas l'écran des augments : ceux-ci se renseignent dans les
            slots ci-dessous.
          </p>
          @if (images().length === 0) {
            <input type="file" accept="image/*" (change)="onFiles($event)" [disabled]="uploading()" />
          }
          @if (uploading()) { <span class="hint">Envoi…</span> }
          @if (images().length > 0) {
            <div class="thumbs">
              <div class="thumb">
                <img [src]="img(images()[0])" alt="spot" />
                <button type="button" (click)="removeImage(0)" aria-label="Retirer">✕</button>
              </div>
            </div>
          }
        </div>

        <!-- Stage -->
        <div class="field">
          <label>Stage du choix <span class="req">*</span></label>
          <div class="stages">
            @for (s of stages; track s) {
              <button type="button" class="stage-btn" [class.active]="stage() === s" (click)="stage.set(s)">
                {{ s }}
              </button>
            }
          </div>
        </div>

        <!-- Title / prompt -->
        <div class="field">
          <label>Titre (optionnel)</label>
          <input type="text" [value]="title()" (input)="title.set($any($event.target).value)" maxlength="128" />
        </div>
        <div class="field">
          <label>Contexte (optionnel)</label>
          <textarea rows="2" [value]="prompt()" (input)="prompt.set($any($event.target).value)"></textarea>
        </div>

        <!-- Slots -->
        <div class="field">
          <label>3 augments proposés <span class="req">*</span></label>
          <p class="hint">Premier choix requis par slot ; le reroll (2ᵉ choix) est optionnel.</p>
          <div class="slots">
            @for (i of [0, 1, 2]; track i) {
              <div class="slot card">
                <span class="slot-tag">Slot {{ i + 1 }}</span>
                <app-augment-picker label="Premier choix" (selected)="onFirst(i, $event)" />
                <app-augment-picker label="Reroll (optionnel)" (selected)="onSecond(i, $event)" />
              </div>
            }
          </div>
        </div>

        <!-- Author pick -->
        <div class="field">
          <label>Ton pick <span class="req">*</span></label>
          <p class="hint">Parmi les augments proposés (premier choix ou reroll renseigné).</p>
          <select [value]="authorPick()" (change)="authorPick.set($any($event.target).value)">
            <option value="">— Choisis ton augment —</option>
            @for (a of options(); track a.ddragonId) {
              <option [value]="a.ddragonId">{{ a.name }}</option>
            }
          </select>
        </div>
        <div class="field">
          <label>Ta justification <span class="req">*</span></label>
          <textarea rows="3" [value]="justification()" (input)="justification.set($any($event.target).value)"
            placeholder="Pourquoi ce choix ?"></textarea>
        </div>

        @if (error()) { <p class="error">{{ error() }}</p> }
        <div class="actions">
          <button class="btn btn-gold" (click)="save()" [disabled]="saving()">
            {{ saving() ? 'Enregistrement…' : 'Publier le spot' }}
          </button>
        </div>
      </div>
    </section>
  `,
  styles: [
    `
      .sc-create { max-width: 820px; margin: 0 auto; padding: 1.5rem; }
      .back { display: inline-block; margin-bottom: 0.75rem; color: var(--muted); }
      .form { padding: 1.25rem; margin-top: 1rem; display: flex; flex-direction: column; gap: 1.1rem; }
      .field { display: flex; flex-direction: column; gap: 0.4rem; }
      .field > label { font-weight: 600; font-size: 0.9rem; }
      .req { color: var(--gold); }
      .hint { color: var(--muted); font-size: 0.8rem; margin: 0; }

      .thumbs { display: flex; flex-wrap: wrap; gap: 0.5rem; margin-top: 0.5rem; }
      .thumb { position: relative; width: 120px; height: 76px; border-radius: var(--r-sm); overflow: hidden; border: 1px solid var(--line-2); }
      .thumb img { width: 100%; height: 100%; object-fit: cover; }
      .thumb button {
        position: absolute; top: 2px; right: 2px; width: 20px; height: 20px;
        border: none; border-radius: 50%; background: rgba(13,21,25,0.8); color: var(--text); cursor: pointer;
      }

      .stages { display: flex; gap: 0.5rem; }
      .stage-btn {
        font-family: var(--font-display); font-weight: 600;
        padding: 0.4rem 1rem; border: 1px solid var(--line-2); background: var(--panel-2);
        color: var(--text); border-radius: var(--r-sm); cursor: pointer;
      }
      .stage-btn.active { background: linear-gradient(180deg, var(--gold-bright), var(--gold)); color: var(--tier-ink); border-color: transparent; }

      .slots { display: grid; gap: 0.75rem; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); }
      .slot { position: relative; padding: 1rem 0.85rem 0.85rem; display: flex; flex-direction: column; gap: 0.6rem; background: var(--panel-2); }
      .slot-tag { font-family: var(--font-display); font-size: 0.72rem; color: var(--gold); letter-spacing: 0.1em; text-transform: uppercase; }

      .error { color: var(--danger); font-size: 0.88rem; margin: 0; }
      .actions { display: flex; justify-content: flex-end; }
    `,
  ],
})
export class SpotcheckCreate {
  private readonly gameData = inject(GameDataStore);
  private readonly svc = inject(SpotcheckService);
  private readonly router = inject(Router);

  protected readonly stages = STAGES;
  protected readonly img = imageUrl;

  protected readonly images = signal<string[]>([]);
  protected readonly uploading = signal(false);
  protected readonly stage = signal<Stage>('2-1');
  protected readonly title = signal('');
  protected readonly prompt = signal('');
  protected readonly firsts = signal<(GameEntity | null)[]>([null, null, null]);
  protected readonly seconds = signal<(GameEntity | null)[]>([null, null, null]);
  protected readonly authorPick = signal('');
  protected readonly justification = signal('');
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  /** Distinct augments the author may pick: every filled first choice + reroll. */
  protected readonly options = computed<GameEntity[]>(() => {
    const seen = new Map<string, GameEntity>();
    for (const a of [...this.firsts(), ...this.seconds()]) if (a) seen.set(a.ddragonId, a);
    return [...seen.values()];
  });

  constructor() {
    this.gameData.load();
  }

  protected async onFiles(e: Event): Promise<void> {
    const input = e.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    this.uploading.set(true);
    this.error.set(null);
    try {
      // A spotcheck carries a single image (the armory screenshot).
      const { path } = await this.svc.uploadImage(file);
      this.images.set([path]);
    } catch {
      this.error.set("Échec de l'envoi de l'image.");
    } finally {
      this.uploading.set(false);
      input.value = '';
    }
  }

  protected removeImage(i: number): void {
    this.images.update((x) => x.filter((_, idx) => idx !== i));
  }

  protected onFirst(i: number, a: GameEntity | null): void {
    this.firsts.update((list) => list.map((v, idx) => (idx === i ? a : v)));
    this.pruneAuthorPick();
  }

  protected onSecond(i: number, a: GameEntity | null): void {
    this.seconds.update((list) => list.map((v, idx) => (idx === i ? a : v)));
    this.pruneAuthorPick();
  }

  /** If the picked augment is no longer among the options, clear it. */
  private pruneAuthorPick(): void {
    if (this.authorPick() && !this.options().some((a) => a.ddragonId === this.authorPick())) {
      this.authorPick.set('');
    }
  }

  protected async save(): Promise<void> {
    this.error.set(null);
    if (this.images().length === 0) { this.error.set('Ajoute une image.'); return; }
    const firsts = this.firsts();
    if (firsts.some((f) => !f)) { this.error.set('Renseigne le premier choix des 3 slots.'); return; }
    const pick = this.options().find((a) => a.ddragonId === this.authorPick());
    if (!pick) { this.error.set('Choisis ton pick parmi les augments proposés.'); return; }
    if (!this.justification().trim()) { this.error.set('Écris ta justification.'); return; }

    const dto: SpotcheckWrite = {
      gameVersionId: this.gameData.gameVersionId(),
      stage: this.stage(),
      title: this.title().trim() || null,
      prompt: this.prompt().trim() || null,
      imagePaths: this.images(),
      slots: firsts.map((f, i) => ({
        slotIndex: i + 1,
        firstAugmentId: f!.id ?? 0,
        secondAugmentId: this.seconds()[i]?.id ?? null,
      })),
      authorPickAugmentId: pick.id ?? 0,
      authorJustification: this.justification().trim(),
    };

    this.saving.set(true);
    try {
      const created = await this.svc.create(dto);
      await this.router.navigate(['/spotcheck', created.id]);
    } catch {
      this.error.set("Échec de l'enregistrement.");
    } finally {
      this.saving.set(false);
    }
  }
}
