import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TutorChatService } from '../../../src/app/core/services/tutor-chat.service';
import { TutorChatResponseDto } from '../../../src/app/core/models/tutor-chat.models';

describe('TutorChatService', () => {
  let service: TutorChatService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(TutorChatService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('Given_Conversation_When_Sending_Then_PostsWholeHistoryAndReturnsReply', () => {
    const history = [
      { role: 'user' as const, content: 'Salut' },
      { role: 'assistant' as const, content: 'Cu ce te ajut?' },
      { role: 'user' as const, content: 'Algoritmi, anul 1' }
    ];
    const reply: TutorChatResponseDto = {
      reply: 'Îți recomand pe Andrei Pavel.',
      suggestedTutors: [{ tutorId: 't-1', name: 'Andrei Pavel', hourlyRate: 120, subjects: ['Algoritmi'] }]
    };
    let received: TutorChatResponseDto | undefined;

    service.send(history).subscribe((response) => (received = response));

    const request = httpMock.expectOne('/api/v2/chat');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ messages: history });
    request.flush(reply);
    expect(received).toEqual(reply);
  });
});
