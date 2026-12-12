import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  input,
  output,
  viewChild
} from '@angular/core';
import { SuggestedTutorDto } from '../../../../core/models/tutor-chat.models';
import { keepTabFocusInside, restoreFocusOnDestroy } from '../../../../core/utils/modal-focus';
import { SuggestedTutorCardComponent } from '../suggested-tutor-card/suggested-tutor-card.component';

@Component({
  selector: 'app-suggested-tutors-modal',
  standalone: true,
  imports: [SuggestedTutorCardComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="modal-backdrop" role="presentation" (click)="onBackdropClick($event)">
      <div
        #dialog
        class="modal-dialog card"
        role="dialog"
        aria-modal="true"
        aria-labelledby="suggested-tutors-title"
        tabindex="-1"
        (keydown)="onKeydown($event)"
      >
        <div class="modal-header">
          <h2 id="suggested-tutors-title">Recommended tutors</h2>
          <button type="button" class="btn-close" aria-label="Close" (click)="closed.emit()">&times;</button>
        </div>
        <p class="text-muted modal-hint">Every tutor the assistant suggested in this conversation, most recent first.</p>
        <ul class="tutor-list">
          @for (tutor of tutors(); track tutor.tutorId) {
            <li><app-suggested-tutor-card [tutor]="tutor" /></li>
          }
        </ul>
      </div>
    </div>
  `,
  styles: `
    .modal-backdrop {
      position: fixed;
      inset: 0;
      z-index: 1000;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 1rem;
      background-color: rgba(15, 23, 42, 0.5);
    }

    .modal-dialog {
      width: 100%;
      max-width: 460px;
      max-height: 85vh;
      overflow-y: auto;
      box-shadow: var(--shadow-lg);
    }

    .modal-dialog:focus {
      outline: none;
    }

    .modal-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      margin-bottom: 0.5rem;
    }

    .modal-header h2 {
      font-size: 1.25rem;
      margin: 0;
    }

    .btn-close {
      background: none;
      border: none;
      font-size: 1.5rem;
      line-height: 1;
      color: var(--slate-400);
      cursor: pointer;
      padding: 0.25rem;
    }

    .btn-close:hover {
      color: var(--primary-900);
    }

    .modal-hint {
      font-size: 0.875rem;
      margin-bottom: 1rem;
    }

    .tutor-list {
      list-style: none;
      margin: 0;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
    }
  `
})
export class SuggestedTutorsModalComponent implements AfterViewInit {
  private readonly dialog = viewChild.required<ElementRef<HTMLElement>>('dialog');

  readonly tutors = input.required<SuggestedTutorDto[]>();
  readonly closed = output<void>();

  constructor() {
    restoreFocusOnDestroy();
  }

  ngAfterViewInit(): void {
    this.dialog().nativeElement.focus();
  }

  onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.preventDefault();
      this.closed.emit();
      return;
    }
    keepTabFocusInside(event, this.dialog().nativeElement);
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.closed.emit();
    }
  }
}
