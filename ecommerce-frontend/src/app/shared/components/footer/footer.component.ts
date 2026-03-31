import { Component } from '@angular/core';

@Component({
  selector: 'app-footer',
  template: `
    <footer class="footer">
      <div class="container">
        <p>&copy; 2024 EcomStore — .NET 8 Microservices + Angular 16</p>
      </div>
    </footer>
  `,
  styles: [`
    .footer {
      background: #263238; color: #b0bec5; text-align: center;
      padding: 16px 0; font-size: 13px;
    }
  `]
})
export class FooterComponent {}
