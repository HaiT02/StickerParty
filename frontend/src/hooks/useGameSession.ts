import { useCallback, useEffect, useRef, useState } from 'react';
import { HubConnectionState, type HubConnection } from '@microsoft/signalr';
import { useToasts } from '../components/Toasts';
import { ApiError, api } from '../lib/api';
import { createGameConnection, hubErrorMessage, ROOM_STATE_EVENT } from '../lib/hub';
import {
  clearGuest,
  clearRoomCode,
  loadGuest,
  loadRoomCode,
  normalizeNickname,
  saveGuest,
  saveProfile,
  saveRoomCode,
} from '../lib/identity';
import type { Composition, CompositionEdit, Guest, RoomSettings, RoomState } from '../lib/types';

export type ConnectionStatus = 'idle' | 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

export interface GameActions {
  updateSettings: (settings: RoomSettings) => Promise<void>;
  startMatch: () => Promise<void>;
  submit: (composition: Composition) => Promise<boolean>;
  /** Story Mode: write what happens next. */
  submitStoryText: (text: string) => Promise<boolean>;
  /** Before the first round: the prompt you wrote for the match. */
  submitWrittenPrompt: (prompt: string) => Promise<boolean>;
  vote: (submissionId: string) => Promise<void>;
  /** Secret Prompt: guess which of the prompt options a creation shows. */
  guess: (submissionId: string, option: number) => Promise<void>;
  advance: () => Promise<void>;
  /** Solo: the host ends the game and every picture is shown. */
  finishSolo: () => Promise<void>;
  /** Solo: start a new picture, or go back to one of yours (or one you help with). */
  newSoloPicture: () => Promise<void>;
  openSoloPicture: (pictureId: string) => Promise<void>;
  /** Solo: send a change to a picture; false when the server refused it. */
  editSoloPicture: (pictureId: string, edit: CompositionEdit) => Promise<boolean>;
  askToHelp: (pictureId: string) => Promise<void>;
  answerHelp: (pictureId: string, requesterId: string, allow: boolean) => Promise<void>;
  /** The owner sends a helper away, or a helper stops helping. */
  stopHelping: (pictureId: string, helperId: string) => Promise<void>;
  returnToLobby: () => Promise<void>;
  leaveRoom: () => Promise<void>;
}

export interface GameSession extends GameActions {
  guest: Guest | null;
  room: RoomState | null;
  status: ConnectionStatus;
  createRoom: (nickname: string, avatar: string) => Promise<void>;
  joinRoom: (nickname: string, avatar: string, code: string) => Promise<void>;
  /** Makes sure there is a guest with this name and character (for the daily challenge). */
  ensureGuest: (nickname: string, avatar: string) => Promise<Guest>;
  /** Use a session from logging in or creating an account. */
  signIn: (session: Guest) => void;
  /** Log out; the next room is played as a new guest. */
  signOut: () => void;
}

/**
 * Owns the guest identity, the SignalR connection and the latest room snapshot.
 * The server is authoritative: the UI renders whatever `roomState` it last received.
 */
export function useGameSession(): GameSession {
  const { showError } = useToasts();
  const [guest, setGuest] = useState<Guest | null>(loadGuest);
  const [room, setRoom] = useState<RoomState | null>(null);
  const [status, setStatus] = useState<ConnectionStatus>('idle');

  const guestRef = useRef(guest);
  const connectionRef = useRef<HubConnection | null>(null);
  const roomCodeRef = useRef<string | null>(null);
  const resumedRef = useRef(false);

  const storeGuest = useCallback((next: Guest) => {
    guestRef.current = next;
    saveGuest(next);
    setGuest(next);
  }, []);

  const applyState = useCallback((state: RoomState) => {
    if (roomCodeRef.current !== state.code) return; // a late message from a room we left
    setRoom((previous) =>
      previous && previous.code === state.code && Date.parse(previous.serverNow) > Date.parse(state.serverNow)
        ? previous
        : state,
    );
  }, []);

  const getConnection = useCallback(async (): Promise<HubConnection> => {
    let connection = connectionRef.current;
    if (!connection) {
      connection = createGameConnection(() => guestRef.current?.token ?? '');
      connection.on(ROOM_STATE_EVENT, applyState);
      connection.onreconnecting(() => setStatus('reconnecting'));
      connection.onreconnected(async () => {
        setStatus('connected');
        const code = roomCodeRef.current;
        if (!code) return;
        try {
          applyState(await connection!.invoke<RoomState>('JoinRoom', code));
        } catch (error) {
          showError(hubErrorMessage(error));
        }
      });
      connection.onclose(() => setStatus('disconnected'));
      connectionRef.current = connection;
    }

    if (connection.state === HubConnectionState.Disconnected) {
      setStatus('connecting');
      await connection.start();
      setStatus('connected');
    }

    return connection;
  }, [applyState, showError]);

  const enterRoom = useCallback(
    async (code: string) => {
      const connection = await getConnection();
      roomCodeRef.current = code;
      try {
        const state = await connection.invoke<RoomState>('JoinRoom', code);
        saveRoomCode(code);
        applyState(state);
      } catch (error) {
        roomCodeRef.current = null;
        throw new Error(hubErrorMessage(error));
      }
    },
    [applyState, getConnection],
  );

  const ensureGuest = useCallback(
    async (nickname: string, avatar: string): Promise<Guest> => {
      const wanted = normalizeNickname(nickname);
      saveProfile({ nickname: wanted, avatar });
      const current = guestRef.current;
      if (current && current.nickname === wanted && current.avatar === avatar) return current;

      if (current) {
        try {
          const renamed = await api.updateGuest(current.token, wanted, avatar);
          storeGuest(renamed);
          return renamed;
        } catch (error) {
          // Unknown or expired guest: fall through and create a fresh one.
          if (!(error instanceof ApiError && (error.status === 401 || error.status === 404))) throw error;
        }
      }

      const created = await api.createGuest(wanted, avatar);
      storeGuest(created);
      return created;
    },
    [storeGuest],
  );

  const createRoom = useCallback(
    async (nickname: string, avatar: string) => {
      const me = await ensureGuest(nickname, avatar);
      const summary = await api.createRoom(me.token);
      await enterRoom(summary.code);
    },
    [ensureGuest, enterRoom],
  );

  const joinRoom = useCallback(
    async (nickname: string, avatar: string, code: string) => {
      const me = await ensureGuest(nickname, avatar);
      await api.joinRoom(me.token, code);
      await enterRoom(code);
    },
    [ensureGuest, enterRoom],
  );

  /** Invokes a hub method and shows rule violations as a toast. Returns false on failure. */
  const invoke = useCallback(
    async (method: string, ...args: unknown[]): Promise<boolean> => {
      try {
        const connection = await getConnection();
        await connection.invoke(method, ...args);
        return true;
      } catch (error) {
        showError(hubErrorMessage(error));
        return false;
      }
    },
    [getConnection, showError],
  );

  const leaveRoom = useCallback(async () => {
    await invoke('LeaveRoom');
    roomCodeRef.current = null;
    clearRoomCode();
    setRoom(null);
  }, [invoke]);

  // Rejoin after a reload: the guest and room code survive in session storage.
  useEffect(() => {
    if (resumedRef.current) return;
    resumedRef.current = true;
    const code = loadRoomCode();
    if (!guestRef.current || !code) return;
    enterRoom(code).catch(() => clearRoomCode());
  }, [enterRoom]);

  const signOut = useCallback(() => {
    clearGuest();
    guestRef.current = null;
    setGuest(null);
  }, []);

  return {
    guest,
    room,
    status,
    createRoom,
    joinRoom,
    ensureGuest,
    signIn: storeGuest,
    signOut,
    leaveRoom,
    updateSettings: async (settings) => void (await invoke('UpdateSettings', settings)),
    startMatch: async () => void (await invoke('StartMatch')),
    submit: (composition) => invoke('SubmitComposition', composition),
    submitStoryText: (text) => invoke('SubmitStoryText', text),
    submitWrittenPrompt: (prompt) => invoke('SubmitWrittenPrompt', prompt),
    vote: async (submissionId) => void (await invoke('CastVote', submissionId)),
    guess: async (submissionId, option) => void (await invoke('GuessPrompt', submissionId, option)),
    advance: async () => void (await invoke('Advance')),
    finishSolo: async () => void (await invoke('FinishSolo')),
    newSoloPicture: async () => void (await invoke('NewSoloPicture')),
    openSoloPicture: async (pictureId) => void (await invoke('OpenSoloPicture', pictureId)),
    editSoloPicture: (pictureId, edit) => invoke('EditSoloPicture', pictureId, edit),
    askToHelp: async (pictureId) => void (await invoke('AskToHelp', pictureId)),
    answerHelp: async (pictureId, requesterId, allow) =>
      void (await invoke('AnswerHelp', pictureId, requesterId, allow)),
    stopHelping: async (pictureId, helperId) => void (await invoke('StopHelping', pictureId, helperId)),
    returnToLobby: async () => void (await invoke('ReturnToLobby')),
  };
}
