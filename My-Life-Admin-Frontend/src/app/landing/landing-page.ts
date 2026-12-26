import { Component, inject } from '@angular/core';
import { AuthDialogs } from '../auth/auth-dialogs';

@Component({
  selector: 'app-landing-page',
  templateUrl: './landing-page.html',
})
export class LandingPage {
  protected readonly dialogs = inject(AuthDialogs);

  protected readonly examples = [
    { title: 'Car inspection', category: 'Car', due: 'In 4 days', soon: true },
    { title: 'Home insurance', category: 'Insurance', due: 'In 18 days', soon: true },
    { title: 'Passport', category: 'Identity', due: 'In 14 months', soon: false },
  ];

  protected readonly features = [
    {
      title: 'Save your documents',
      description: 'Upload a file or take a photo. We read it and fill in the details for you.',
      icon: 'M3 16.5v2.25A2.25 2.25 0 005.25 21h13.5A2.25 2.25 0 0021 18.75V16.5m-13.5-9L12 3m0 0l4.5 4.5M12 3v13.5',
    },
    {
      title: 'See what expires',
      description: 'Every expiry date ends up in your calendar, with the closest one first.',
      icon: 'M6.75 3v2.25M17.25 3v2.25M3 18.75V7.5a2.25 2.25 0 012.25-2.25h13.5A2.25 2.25 0 0121 7.5v11.25m-18 0A2.25 2.25 0 005.25 21h13.5A2.25 2.25 0 0021 18.75m-18 0v-7.5A2.25 2.25 0 015.25 9h13.5A2.25 2.25 0 0121 11.25v7.5',
    },
    {
      title: 'Get reminded in time',
      description: 'We email you before something expires. You choose how long before.',
      icon: 'M14.86 17.08a23.85 23.85 0 005.45-1.31A8.97 8.97 0 0118 9.75V9A6 6 0 006 9v.75a8.97 8.97 0 01-2.31 6.02c1.73.64 3.56 1.09 5.45 1.31m5.72 0a24.26 24.26 0 01-5.72 0m5.72 0a3 3 0 11-5.72 0',
    },
    {
      title: 'Ask about them',
      description: 'Ask the AI assistant instead of searching through your papers.',
      icon: 'M8 12h.01M12 12h.01M16 12h.01M21 12c0 4.56-4.03 8.25-9 8.25a9.76 9.76 0 01-2.56-.34A5.97 5.97 0 015.41 20.97a5.97 5.97 0 01-.47-.07 4.48 4.48 0 00.98-2.02c.09-.46-.13-.9-.47-1.23C3.93 16.18 3 14.19 3 12c0-4.56 4.03-8.25 9-8.25s9 3.69 9 8.25z',
    },
  ];
}
