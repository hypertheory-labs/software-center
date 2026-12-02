import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { retry, throwError, timer } from 'rxjs';
import { Intent } from './intent';

/** The BFF read it and said no. Anything else (no reply, a 409, a 500) and we can't be sure. */
export const isRefusal = (e: unknown): e is HttpErrorResponse =>
  e instanceof HttpErrorResponse && [400, 401, 403, 422].includes(e.status);

export class IntentsApi {
  #client = inject(HttpClient);

  mine() {
    return this.#client.get<Intent[]>('/api/intents');
  }

  /** Trying again by itself is fine: it's the same id, so it's the same request. */
  ask(id: string, kind: string, ask: unknown) {
    return this.#client
      .post<Intent>(`/api/intents/${kind}`, ask, {
        headers: { 'Idempotency-Key': id },
        timeout: 5_000,
      })
      .pipe(retry({ count: 2, delay: (e) => (isRefusal(e) ? throwError(() => e) : timer(1_000)) }));
  }
}
