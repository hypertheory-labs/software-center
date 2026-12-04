import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { Role } from '../auth/auth-api';
import { authStore } from '../auth/auth-store';
import { peopleEvents } from './people-events';
import { peopleStore } from './people-store';

@Component({
  selector: 'app-people-page',
  imports: [DatePipe],
  template: `
    <div class="flex flex-col gap-4 p-4">
      <div class="flex items-center justify-between">
        <h2 class="text-2xl font-bold text-accent">People</h2>
        @if (auth.isAdmin()) {
          <button class="btn btn-sm" (click)="events.lookedAgain()">Look again</button>
        }
      </div>
      @if (auth.isAdmin()) {
        <p class="text-sm opacity-70">Everyone who has signed in, the newest first.</p>
        <ul class="list">
          @for (person of store.people(); track person.id) {
            <li class="list-row items-center">
              <div class="list-col-grow">
                <p>{{ person.name }}</p>
                <p class="text-sm opacity-70">since {{ person.arrivedAt | date: 'medium' }}</p>
              </div>
              @if (person.role === 'Admin') {
                <span class="badge badge-primary">Admin</span>
              } @else {
                <div class="join" role="group" [attr.aria-label]="'What ' + person.name + ' is'">
                  @for (role of roles; track role) {
                    <button
                      class="btn btn-sm join-item"
                      [class.btn-primary]="person.role === role"
                      [attr.aria-pressed]="person.role === role"
                      (click)="events.roleChosen({ person, role })"
                    >
                      {{ role }}
                    </button>
                  }
                </div>
              }
            </li>
          }
        </ul>
      } @else {
        <p>This page is for the admin.</p>
      }
    </div>
  `,
})
export class PeoplePage {
  protected readonly auth = inject(authStore);
  protected readonly store = inject(peopleStore);
  protected readonly events = injectDispatch(peopleEvents);
  protected readonly roles: Role[] = ['Newcomer', 'Member', 'Manager'];

  constructor() {
    this.events.opened();
  }
}
