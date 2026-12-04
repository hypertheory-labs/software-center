import { HttpClient } from '@angular/common/http';
import { inject } from '@angular/core';

export type Role = 'Newcomer' | 'Member' | 'Manager' | 'Admin';

export type User = {
  name: string | null;
  isAuthenticated: boolean;
  claims: { type: string; value: string }[];
}
export class AuthApi {
  #client = inject(HttpClient);

  getUser() {
    // fake classroom stuff.
    return this.#client.get<User>('/api/user');
  }
}
