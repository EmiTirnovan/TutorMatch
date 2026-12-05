import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { ChatMessageDto, TutorChatResponseDto } from '../models/tutor-chat.models';

@Injectable({
  providedIn: 'root'
})
export class TutorChatService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v2/chat';

  /** Sends the whole conversation; the server keeps no chat state between requests. */
  send(messages: ChatMessageDto[]): Observable<TutorChatResponseDto> {
    return this.http.post<TutorChatResponseDto>(this.url, { messages });
  }
}
