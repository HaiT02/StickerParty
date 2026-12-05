import type { AvatarOption, Guest, MatchSummary, RoomSummary, Sticker } from './types';

/** Error with a readable message taken from the server's problem details. */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string | undefined;

  constructor(message: string, status: number, code?: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
  }
}

interface ProblemDetails {
  title?: string;
  code?: string;
  errors?: Record<string, string[]>;
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT';
  body?: unknown;
  token?: string;
}

async function request<T>(path: string, { method = 'GET', body, token }: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (token) headers.Authorization = `Bearer ${token}`;

  let response: Response;
  try {
    response = await fetch(path, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    throw new ApiError('Could not reach the server. Check your connection and try again.', 0);
  }

  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as ProblemDetails | null;
    throw new ApiError(describeProblem(problem, response.status), response.status, problem?.code);
  }

  return (await response.json()) as T;
}

export function describeProblem(problem: ProblemDetails | null, status: number): string {
  if (status === 429) return 'Too many requests. Please wait a moment and try again.';

  const validation = problem?.errors && Object.values(problem.errors).flat()[0];
  if (validation) return validation;

  if (problem?.title && !problem.title.startsWith('One or more validation errors')) return problem.title;

  return `Something went wrong (error ${status}). Please try again.`;
}

export const api = {
  createGuest: (nickname: string, avatar: string) =>
    request<Guest>('/api/guests', { method: 'POST', body: { nickname, avatar } }),

  updateGuest: (token: string, nickname: string, avatar: string) =>
    request<Guest>('/api/guests/me', { method: 'PUT', body: { nickname, avatar }, token }),

  avatars: () => request<AvatarOption[]>('/api/avatars'),

  createRoom: (token: string) => request<RoomSummary>('/api/rooms', { method: 'POST', token }),

  getRoom: (code: string) => request<RoomSummary>(`/api/rooms/${encodeURIComponent(code)}`),

  joinRoom: (token: string, code: string) =>
    request<RoomSummary>(`/api/rooms/${encodeURIComponent(code)}/players`, { method: 'POST', token }),

  getMatches: (code: string) => request<MatchSummary[]>(`/api/rooms/${encodeURIComponent(code)}/matches`),

  getStickers: () => request<Sticker[]>('/api/stickers'),
};
