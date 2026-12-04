import { HttpClient } from '@angular/common/http';
import { inject } from '@angular/core';
import { Role } from '../auth/auth-api';

/** Somebody who has signed in. The version says which one of them we were looking at when we changed them. */
export type Person = { id: string; name: string; role: Role; version: number; arrivedAt: string };

/** Only for the admin. The BFF forwards these to People, which decides for itself. */
export class PeopleApi {
  #client = inject(HttpClient);

  list() {
    return this.#client.get<Person[]>('/api/people');
  }

  change({ id, version }: Person, role: Role) {
    return this.#client.put<Person>(`/api/people/${id}/role`, { role, version });
  }
}
