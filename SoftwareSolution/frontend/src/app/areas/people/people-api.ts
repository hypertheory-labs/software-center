import { HttpClient } from '@angular/common/http';
import { inject } from '@angular/core';
import { Role } from '../auth/auth-api';

/** Somebody who has signed in. The version says which one of them we were looking at when we changed them. */
export type Person = { id: string; name: string; role: Role; version: number; arrivedAt: string };

/** What the admin asks for, as an intent. The name is only for their page: nothing is decided by it. */
export type ChangeRoleAsk = { personId: string; role: Role; version: number; name: string };

/** Only for the admin. The BFF forwards this to People. Changing somebody is an intent ("change-role"). */
export class PeopleApi {
  #client = inject(HttpClient);

  list() {
    return this.#client.get<Person[]>('/api/people');
  }
}
