import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthService } from '../services/auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const token = authService.getToken();

  // Only attach Bearer token to relative same-origin API paths; never leak tokens to external or protocol-relative URLs (e.g. //evil.com).
  const isSafeSameOriginUrl =
    req.url.startsWith('/') && !req.url.startsWith('//') && !req.url.includes('\\');

  if (token && isSafeSameOriginUrl) {
    req = req.clone({
      setHeaders: {
        Authorization: `Bearer ${token}`
      }
    });
  }

  return next(req);
};
