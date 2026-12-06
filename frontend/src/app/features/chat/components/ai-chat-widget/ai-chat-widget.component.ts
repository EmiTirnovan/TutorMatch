import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
  signal,
  viewChild
} from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../../../../core/services/auth.service';
import { TutorChatComponent } from '../tutor-chat/tutor-chat.component';

/** Floating button in the bottom-right corner that opens the tutor assistant in a panel above the page. */
@Component({
  selector: 'app-ai-chat-widget',
  standalone: true,
  imports: [TutorChatComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './ai-chat-widget.component.html',
  styleUrl: './ai-chat-widget.component.css'
})
export class AiChatWidgetComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly panel = viewChild<ElementRef<HTMLElement>>('panel');
  private readonly fab = viewChild.required<ElementRef<HTMLButtonElement>>('fab');

  readonly open = signal(false);

  toggle(): void {
    if (this.open()) {
      this.close();
      return;
    }
    if (!this.auth.isAuthenticated()) {
      this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    this.open.set(true);
    afterNextRender(() => this.panel()?.nativeElement.querySelector<HTMLElement>('textarea')?.focus(), {
      injector: this.injector
    });
  }

  close(): void {
    this.open.set(false);
    this.fab().nativeElement.focus();
  }

  onKeydown(event: KeyboardEvent): void {
    // The tutor list inside the panel handles its own Escape first.
    if (event.key === 'Escape' && !event.defaultPrevented) {
      event.preventDefault();
      this.close();
    }
  }
}
