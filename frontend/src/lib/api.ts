import type {
  Account,
  Challenge,
  ChallengeEntry,
  Composition,
  AvatarOption,
  GifKind,
  GifPage,
  Guest,
  ImageUpload,
  MatchSummary,
  RoomSummary,
  SavedSticker,
  Sticker,
} from './types';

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
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE';
  body?: unknown;
  token?: string;
}

async function request<T>(path: string, { method = 'GET', body, token }: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' };
  const isForm = body instanceof FormData;
  // The browser sets the multipart boundary itself for form data.
  if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json';
  if (token) headers.Authorization = `Bearer ${token}`;

  let response: Response;
  try {
    response = await fetch(path, {
      method,
      headers,
      body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
    });
  } catch {
    throw new ApiError('Could not reach the server. Check your connection and try again.', 0);
  }

  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as ProblemDetails | null;
    throw new ApiError(describeProblem(problem, response.status), response.status, problem?.code);
  }

  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}

function pictureForm(picture: Blob, name?: string): FormData {
  const form = new FormData();
  form.append('file', picture, 'sticker');
  if (name !== undefined) form.append('name', name);
  return form;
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

  /** With a guest token, the guest becomes the account and keeps their match history. */
  createAccount: (
    details: { username: string; password: string; nickname?: string; avatar?: string },
    guestToken?: string,
  ) => request<Guest>('/api/accounts', { method: 'POST', body: details, token: guestToken }),

  login: (username: string, password: string) =>
    request<Guest>('/api/accounts/login', { method: 'POST', body: { username, password } }),

  account: (token: string) => request<Account>('/api/accounts/me', { token }),

  /** Uploads a picture so it can be placed on a canvas and seen by everyone in the room. */
  uploadImage: (token: string, picture: Blob) =>
    request<ImageUpload>('/api/images', { method: 'POST', body: pictureForm(picture), token }),

  savedStickers: (token: string) => request<SavedSticker[]>('/api/accounts/me/stickers', { token }),

  saveSticker: (token: string, picture: Blob, name: string) =>
    request<SavedSticker>('/api/accounts/me/stickers', {
      method: 'POST',
      body: pictureForm(picture, name),
      token,
    }),

  deleteSticker: (token: string, id: string) =>
    request<void>(`/api/accounts/me/stickers/${encodeURIComponent(id)}`, { method: 'DELETE', token }),

  avatars: () => request<AvatarOption[]>('/api/avatars'),

  createRoom: (token: string) => request<RoomSummary>('/api/rooms', { method: 'POST', token }),

  getRoom: (code: string) => request<RoomSummary>(`/api/rooms/${encodeURIComponent(code)}`),

  joinRoom: (token: string, code: string) =>
    request<RoomSummary>(`/api/rooms/${encodeURIComponent(code)}/players`, { method: 'POST', token }),

  getMatches: (code: string) => request<MatchSummary[]>(`/api/rooms/${encodeURIComponent(code)}/matches`),

  getStickers: () => request<Sticker[]>('/api/stickers'),

  challenge: (token: string) => request<Challenge>('/api/challenge', { token }),

  enterChallenge: (token: string, composition: Composition) =>
    request<ChallengeEntry>('/api/challenge/entries', { method: 'POST', body: { composition }, token }),

  searchGifs: (token: string, kind: GifKind, search: string, offset = 0) =>
    request<GifPage>(
      `/api/gifs?${new URLSearchParams({ kind, search, offset: String(offset) }).toString()}`,
      { token },
    ),

  likeChallengeEntry: (token: string, id: string, liked: boolean) =>
    request<void>(`/api/challenge/entries/${encodeURIComponent(id)}/like`, {
      method: liked ? 'PUT' : 'DELETE',
      token,
    }),
};
