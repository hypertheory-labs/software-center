import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { Role } from '../auth/auth-api';
import { authStore } from '../auth/auth-store';
import { aboutPeople } from '../intents/intent';
import { intentEvents } from '../intents/intents-events';
import { intentsStore } from '../intents/intents-store';
import { MyIntents } from '../intents/widgets/my-intents';
import { ChangeRoleAsk, Person } from './people-api';
import { peopleEvents } from './people-events';
import { peopleStore } from './people-store';

@Component({
  selector: 'app-people-page',
  imports: [DatePipe, MyIntents],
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
        <ul class="list" data-list="people">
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
                      [disabled]="waitingFor().has(person.id)"
                      (click)="choose(person, role)"
                    >
                      {{ role }}
                    </button>
                  }
                </div>
              }
            </li>
          }
        </ul>
        <app-my-intents [kinds]="aboutPeople" />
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
  protected readonly aboutPeople = aboutPeople;
  readonly #intents = injectDispatch(intentEvents);
  readonly #asked = inject(intentsStore);

  /**
   * Who we've asked about and haven't heard. Their buttons wait: another click would be sent with the version this one is
   * about to make old.
   */
  protected readonly waitingFor = computed(
    () =>
      new Set(
        this.#asked
          .entities()
          .filter(
            (i) =>
              i.kind === 'change-role' &&
              (i.status === 'sending' || i.status === 'pending' || i.status === 'unsure'),
          )
          .map((i) => (i.ask as ChangeRoleAsk).personId),
      ),
  );

  protected choose(person: Person, role: Role) {
    if (person.role === role || this.waitingFor().has(person.id)) return;
    const ask: ChangeRoleAsk = {
      personId: person.id,
      role,
      version: person.version,
      name: person.name,
    };
    this.#intents.asked({ id: crypto.randomUUID(), kind: 'change-role', ask });
  }

  constructor() {
    this.events.opened();
  }
}
