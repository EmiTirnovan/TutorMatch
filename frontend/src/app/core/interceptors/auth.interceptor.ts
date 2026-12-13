import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';

const AUTH_BYPASS_PATHS = [
  '/api/auth/login',
  '/api/auth/register',
  '/api/auth/google',
  '/api/auth/refresh',
  '/api/auth/logout'
];

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const token = authService.getToken();

  // Only attach Bearer token to relative same-origin API paths; never leak tokens to external or protocol-relative URLs (e.g. //evil.com).
  const isSafeSameOriginUrl =
    req.url.startsWith('/') && !req.url.startsWith('//') && !req.url.includes('\\');
  const isAuthEndpoint = AUTH_BYPASS_PATHS.some(
    (path) => req.url === path || req.url.startsWith(`${path}?`)
  );

  let outgoingReq = req;
  if (token && isSafeSameOriginUrl && !isAuthEndpoint) {
    outgoingReq = req.clone({
      setHeaders: {
        Authorization: `Bearer ${token}`
      }
    });
  }

  return next(outgoingReq).pipe(
    catchError((error: unknown) => {
      if (
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        isSafeSameOriginUrl &&
        !isAuthEndpoint &&
        authService.getRefreshToken()
      ) {
        return authService.refreshAccessToken().pipe(
          catchError((refreshError) => {
            authService.handleSessionExpired();
            return throwError(() => refreshError);
          }),
          switchMap((authResponse) => {
            const retriedReq = req.clone({
              setHeaders: {
                Authorization: `Bearer ${authResponse.token}`
              }
            });
            return next(retriedReq);
          })
        );
      }

      return throwError(() => error);
    })
  );
};
