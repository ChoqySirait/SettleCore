import { describe, expect, it } from 'vitest';
import { ApiError, parseApiErrorResponse } from '../api/client';

describe('parseApiErrorResponse', () => {
  it('parses RFC 7807 ProblemDetails JSON including errorCode', async () => {
    const body = JSON.stringify({
      title: 'Domain rule violation',
      status: 422,
      detail: 'Cannot reverse a journal entry that is already a reversal.',
      errorCode: 'INVALID_DOMAIN_STATE',
    });

    const response = new Response(body, {
      status: 422,
      headers: { 'Content-Type': 'application/problem+json' },
    });

    const err = await parseApiErrorResponse(response);

    expect(err).toBeInstanceOf(ApiError);
    expect(err.status).toBe(422);
    expect(err.title).toBe('Domain rule violation');
    expect(err.detail).toBe('Cannot reverse a journal entry that is already a reversal.');
    expect(err.errorCode).toBe('INVALID_DOMAIN_STATE');
  });

  it('falls back cleanly on non-JSON error responses', async () => {
    const response = new Response('Service Unavailable', {
      status: 503,
      statusText: 'Service Unavailable',
      headers: { 'Content-Type': 'text/plain' },
    });

    const err = await parseApiErrorResponse(response);

    expect(err.status).toBe(503);
    expect(err.title).toBe('Service Unavailable');
    expect(err.detail).toBe('Service Unavailable');
    expect(err.errorCode).toBeUndefined();
  });
});
