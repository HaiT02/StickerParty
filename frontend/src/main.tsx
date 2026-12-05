import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import '@fontsource/patrick-hand/400.css';
import '@fontsource-variable/nunito';
import './styles/global.css';
import App from './App';
import { ToastProvider } from './components/Toasts';
import { unlockAudioOnFirstGesture } from './lib/sound';

unlockAudioOnFirstGesture();

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <ToastProvider>
      <App />
    </ToastProvider>
  </StrictMode>,
);
