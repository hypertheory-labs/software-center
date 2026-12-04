import { Component, inject } from '@angular/core';
import { authStore } from './areas/auth/auth-store';

@Component({
  selector: 'app-home',
  template: `<div class="p-4 prose">
    <h2 class="text-2xl font-bold text-secondary">Software Center</h2>
    <p>Welcome to the Software Center.</p>
    @if (auth.isLoggedIn()) {
      @if (auth.isSoftwareCenterManager()) {
        <p>You are a manager.</p>
      }
      @if (auth.isAdmin()) {
        <p>You say who's a manager. The list is under People.</p>
      }
      @if (auth.isSoftwareCenterEmployee()) {
        <p>You Work in the software center.</p>
      }
    } @else {
      <p>You may browse the vendor list and the catalog.</p>
    }
  </div> `,
  imports: [],
})
export class Home {
  private readonly auth = inject(authStore);
}
