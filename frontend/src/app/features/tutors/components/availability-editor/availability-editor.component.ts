import { Component, DestroyRef, Input, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subscription } from 'rxjs';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TutorService } from '../../../../core/services/tutor.service';
import { UserContextService } from '../../../../core/services/user-context.service';
import { DateRangeDto } from '../../../../core/models/date-range.dto';
import { TutorDetailsResponse } from '../../../../core/models/tutor.models';

// Robust UTC timestamp parser that handles SQLite strings with or without 'Z'
export function parseUtc(value: string): number {
  return Date.parse(/(Z|[+-]\d{2}:\d{2})$/i.test(value) ? value : `${value}Z`);
}

@Component({
  selector: 'app-availability-editor',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './availability-editor.component.html',
  styleUrl: './availability-editor.component.css'
})
export class AvailabilityEditorComponent implements OnInit {
  private readonly tutorService = inject(TutorService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  // The latest load wins: starting a new one cancels the previous request still in flight.
  private availabilityLoad?: Subscription;
  readonly userContext = inject(UserContextService);

  @Input() tutorId: string = '';
  @Input() isEmbedded: boolean = false;

  readonly userRole = this.userContext.currentRole;
  readonly canEdit = computed(() => this.isEmbedded || this.userRole() === 'tutor');

  readonly slots = signal<DateRangeDto[]>([]);
  readonly isLoading = signal(false);
  readonly isSaving = signal(false);
  readonly hasUnsavedChanges = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);
  readonly validationError = signal<string | null>(null);

  // New slot form state
  newStart: string = '';
  newEnd: string = '';

  ngOnInit(): void {
    if (this.isEmbedded && this.tutorId) {
      this.setDefaultSlotTimes();
      return;
    }

    const handleId = (id: string | null) => {
      if (id) {
        this.tutorId = id;
      } else if (!this.tutorId) {
        this.tutorId = this.userContext.tutorId();
      }

      if (this.tutorId && !this.isEmbedded) {
        this.loadTutorAvailability();
      } else {
        this.setDefaultSlotTimes();
      }
    };

    if (this.route?.paramMap) {
      this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
        handleId(params.get('id'));
      });
    } else {
      const routeId = this.route?.snapshot?.paramMap?.get('id');
      handleId(routeId);
    }
  }

  loadTutorAvailability(): void {
    this.availabilityLoad?.unsubscribe();
    if (!this.tutorId) {
      this.tutorId = this.userContext.tutorId();
    }
    if (!this.tutorId) {
      this.errorMessage.set('Could not load tutor availability. Please verify the tutor ID.');
      this.isLoading.set(false);
      this.setDefaultSlotTimes();
      return;
    }

    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.availabilityLoad = this.tutorService
      .getTutorById(this.tutorId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (tutor: TutorDetailsResponse) => {
          const normalized = (tutor.availability || []).map(s => ({
            start: new Date(parseUtc(s.start)).toISOString(),
            end: new Date(parseUtc(s.end)).toISOString()
          }));
          this.slots.set(normalized);
          this.hasUnsavedChanges.set(false);
          this.isLoading.set(false);
          this.setDefaultSlotTimes();
        },
        error: () => {
          this.errorMessage.set('Could not load tutor availability. Please verify the tutor ID.');
          this.isLoading.set(false);
          this.setDefaultSlotTimes();
        }
      });
  }

  setDefaultSlotTimes(): void {
    const now = new Date();
    // Round to tomorrow 10:00
    const tomorrow = new Date(now);
    tomorrow.setDate(tomorrow.getDate() + 1);
    tomorrow.setHours(10, 0, 0, 0);

    const tomorrowEnd = new Date(tomorrow);
    tomorrowEnd.setHours(12, 0, 0, 0);

    this.newStart = this.formatDateTimeLocal(tomorrow);
    this.newEnd = this.formatDateTimeLocal(tomorrowEnd);
  }

  formatDateTimeLocal(date: Date): string {
    const pad = (n: number) => n.toString().padStart(2, '0');
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
  }

  validateNewSlot(startIso: string, endIso: string): string | null {
    if (!startIso || !endIso) {
      return 'Please choose both a start date/time and an end date/time.';
    }

    const startMs = parseUtc(startIso);
    const endMs = parseUtc(endIso);

    if (isNaN(startMs) || isNaN(endMs)) {
      return 'Invalid date/time format.';
    }

    if (startMs >= endMs) {
      return 'Start time must be strictly before end time.';
    }

    // Check for overlap with existing slots in list
    const currentSlots = this.slots();
    for (let i = 0; i < currentSlots.length; i++) {
      const existing = currentSlots[i];
      const exStartMs = parseUtc(existing.start);
      const exEndMs = parseUtc(existing.end);

      // Overlap condition: start < exEnd && end > exStart
      if (startMs < exEndMs && endMs > exStartMs) {
        return `Slot overlaps with existing interval: ${this.formatReadableRange(existing.start, existing.end)}`;
      }
    }

    return null;
  }

  addSlot(): void {
    if (!this.canEdit()) {
      this.validationError.set('Students cannot add availability intervals. Switch to Tutor View to edit.');
      return;
    }

    this.validationError.set(null);
    this.successMessage.set(null);

    const startIso = new Date(this.newStart).toISOString();
    const endIso = new Date(this.newEnd).toISOString();

    const error = this.validateNewSlot(startIso, endIso);
    if (error) {
      this.validationError.set(error);
      return;
    }

    const updated = [...this.slots(), { start: startIso, end: endIso }];
    // Sort chronologically
    updated.sort((a, b) => parseUtc(a.start) - parseUtc(b.start));
    this.slots.set(updated);
    this.hasUnsavedChanges.set(true);

    // Prepare next suggestion
    const nextStart = new Date(this.newEnd);
    nextStart.setHours(nextStart.getHours() + 1);
    const nextEnd = new Date(nextStart);
    nextEnd.setHours(nextEnd.getHours() + 2);
    this.newStart = this.formatDateTimeLocal(nextStart);
    this.newEnd = this.formatDateTimeLocal(nextEnd);
  }

  removeSlot(index: number): void {
    if (!this.canEdit()) {
      return;
    }

    const updated = [...this.slots()];
    updated.splice(index, 1);
    this.slots.set(updated);
    this.hasUnsavedChanges.set(true);
    this.successMessage.set(null);
  }

  saveAvailability(): void {
    if (!this.canEdit()) {
      this.errorMessage.set('Students cannot update or save tutor availability.');
      return;
    }

    if (!this.tutorId) {
      this.tutorId = this.userContext.tutorId();
    }

    if (!this.tutorId) {
      this.errorMessage.set('Cannot save availability: Tutor ID is missing.');
      return;
    }

    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.tutorService
      .updateAvailability(this.tutorId, { availability: this.slots() })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.isSaving.set(false);
          this.hasUnsavedChanges.set(false);
          this.successMessage.set('Availability intervals updated and saved successfully.');
        },
        error: (err: any) => {
          this.isSaving.set(false);
          const serverDesc = err?.error?.description || err?.error?.detail || err?.error?.title;
          let message = serverDesc;
          if (!message) {
            message = err?.message || 'Failed to update availability on server. Please check your connection.';
          }
          if (serverDesc && (serverDesc.includes('suprapun') || serverDesc.includes('overlap'))) {
            message = `Overlapping intervals detected on server: ${serverDesc}. Please adjust or remove conflicting intervals.`;
          }
          this.errorMessage.set(message);
        }
      });
  }

  formatReadableRange(startStr: string, endStr: string): string {
    const s = new Date(parseUtc(startStr));
    const e = new Date(parseUtc(endStr));
    const dateFormatted = s.toLocaleDateString(undefined, {
      weekday: 'short',
      year: 'numeric',
      month: 'short',
      day: 'numeric'
    });
    const startTime = s.toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit' });
    const endTime = e.toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit' });

    return `${dateFormatted}, ${startTime} – ${endTime}`;
  }

  calculateDurationHours(startStr: string, endStr: string): string {
    const diffMs = parseUtc(endStr) - parseUtc(startStr);
    const hours = diffMs / (1000 * 60 * 60);
    return hours === 1 ? '1 hr' : `${hours.toFixed(1)} hrs`;
  }
}
