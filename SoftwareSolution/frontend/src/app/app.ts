import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { authStore } from './areas/auth/auth-store';
import { ErrorList } from './areas/errors/widgets/error-list';
import { intentsStore } from './areas/intents/intents-store';
import { liveStore } from './areas/live/live-store';
import { LoginState } from './areas/auth/widgets/login-state';

@Component({
  imports: [RouterLink, RouterOutlet, ErrorList, RouterLinkActive, LoginState],
  selector: 'app-root',
  styles: [],
  template: `
    @if (auth.isLoggedIn()) {
      @if (!live.connected()) {
        <span role="status" class="badge badge-warning">Not live: what you see may be behind</span>
      }
    }
    <nav>
      <ul class="menu bg-base-200 lg:menu-horizontal rounded-box rounded-l-none mt-2">
        <li>
          <a routerLink="" class="font-extrabold text-accent">SOFTWARE CENTER</a>
        </li>
        <li>
          <a routerLink="vendors" routerLinkActive="dock-active">
            <svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 24 24">
              <!-- Icon from UIX Icons Solid by MD Rakib Shekh - https://github.com/mdrakibshekh/uix-icons/blob/main/LICENSE -->
              <path
                fill="currentColor"
                fill-rule="evenodd"
                d="M8.464 3.714Q7 5.179 7 7.25t1.464 3.536T12 12.25t3.536-1.464Q17 9.321 17 7.25t-1.464-3.536Q14.071 2.25 12 2.25T8.464 3.714m8.786 8.536V15H15.5q-2.25 0-2.25 2.25V20q0 2.25 2.25 2.25h5q2.25 0 2.25-2.25v-2.75q0-1.5-1-2v-3q0-.093-.023-.182q-.022-.09-.066-.172q-.043-.082-.106-.15q-.062-.069-.139-.12l-.75-.5q-.092-.062-.199-.094Q20.361 11 20.25 11t-.217.032t-.199.094l-.334.223l-.334-.223q-.092-.062-.199-.094Q18.861 11 18.75 11t-.217.032t-.199.094l-.75.5q-.077.051-.139.12q-.063.068-.106.15q-.044.082-.066.172t-.023.182m3 2.75h-1.5v-2.349l.334.223q.092.062.199.094q.106.032.217.032t.217-.032t.199-.094l.334-.223zm-8.25.5q.151 0 .299.002q.404-.977 1.353-1.409Q12.859 14 12 14q-3.924 0-6.483 1.933Q2.75 18.022 2.75 21.5q0 .074.014.146q.015.073.043.141t.069.13q.041.061.094.113q.052.053.113.094t.13.069t.141.043t.146.014t.146-.014q.073-.015.141-.043t.13-.069t.113-.094q.053-.052.094-.113t.069-.13t.043-.141t.014-.146q0-6 7.75-6m8.5 1q.75 0 .75.75v1h-6.5v-1q0-.75.75-.75h.5q-.074 0-.146.014q-.073.015-.141.043t-.13.069t-.113.094q-.053.052-.094.113t-.069.13t-.043.141t-.014.146t.014.146q.015.073.043.141t.069.13q.041.061.094.113q.052.053.113.094t.13.069t.141.043T16 18h.01q.074 0 .146-.014q.073-.015.141-.043t.13-.069t.113-.094q.053-.052.094-.113t.069-.13t.043-.141t.014-.146t-.014-.146q-.015-.073-.043-.141t-.069-.13q-.041-.061-.094-.113q-.052-.053-.113-.094t-.13-.069t-.141-.043t-.146-.014zM14.75 20v-.25h6.5V20q0 .75-.75.75h-5q-.75 0-.75-.75"
              />
            </svg>
            <span class="dock-label">Vendors</span>
          </a>
        </li>
        <li>
          <a routerLink="catalog" routerLinkActive="dock-active">
            <svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 24 24">
              <!-- Icon from UIX Icons Sharp by MD Rakib Shekh - https://github.com/mdrakibshekh/uix-icons/blob/main/LICENSE -->
              <path
                fill="none"
                stroke="currentColor"
                stroke-linecap="square"
                stroke-miterlimit="3.5"
                stroke-width="1.5"
                d="M3 21h18M3 11.5h18M4.5 4h3v7.5h-3ZM9 5.5h3v6H9ZM13.5 4h3v7.5h-3ZM5 14h3v7H5Zm5 1.5h3V21h-3Zm5.5 5.5l1.5-7l3 .75L18.5 21Z"
              />
            </svg>
            <span class="dock-label">Catalog</span>
          </a>
        </li>
        <li>
          <a>
            <svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 24 24">
              <!-- Icon from Boxicons by Boxicons - https://github.com/box-icons/boxicons-core/blob/main/LICENSE -->
              <path
                fill="currentColor"
                d="M12 12c2.76 0 5-2.24 5-5s-2.24-5-5-5s-5 2.24-5 5s2.24 5 5 5m0-8c1.65 0 3 1.35 3 3s-1.35 3-3 3s-3-1.35-3-3s1.35-3 3-3M4 22h16c.55 0 1-.45 1-1v-1c0-3.86-3.14-7-7-7h-4c-3.86 0-7 3.14-7 7v1c0 .55.45 1 1 1m6-7h4c2.76 0 5 2.24 5 5H5c0-2.76 2.24-5 5-5"
              />
            </svg>
            <span class="dock-label">{{ auth.userName() }}</span>
          </a>
        </li>
      </ul>
    </nav>
    <app-error-list />
    <div class="container mx-auto mb-32 m-4 rounded-lg drop-shadow-2xl bg-base-200">
      <router-outlet />
    </div>
    <footer
      class="footer sm:footer-horizontal footer-center bg-base-300 text-base-content p-4 bottom-0 fixed"
    >
      <div class="flex flex-row gap-2 p-2">
        @if (auth.isLoggedIn()) {
          <div
            class="badge"
            [class.badge-primary]="auth.isSoftwareCenterManager()"
            [class.badge-outline]="auth.isSoftwareCenterManager()"
            [class.badge-dash]="!auth.isSoftwareCenterManager()"
          >
            Software Center Manager
          </div>
          <div
            class="badge"
            [class.badge-primary]="auth.isSoftwareCenterEmployee()"
            [class.badge-outline]="auth.isSoftwareCenterEmployee()"
            [class.badge-dash]="!auth.isSoftwareCenterEmployee()"
          >
            Software Center Employee
          </div>

          <div class="badge badge-outline badge-primary">Employee</div>
        }
        <app-auth-login-state />
      </div>
    </footer>
  `,
})
export class App {
  private readonly auth = inject(authStore);
  private readonly live = inject(liveStore);
  private readonly intents = inject(intentsStore);
}
