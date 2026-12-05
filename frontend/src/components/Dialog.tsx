import { useEffect, useId, useRef, type ReactNode } from 'react';

interface DialogProps {
  open: boolean;
  onClose: () => void;
  title: string;
  children: ReactNode;
  /** "sheet" is a centred card; "fullscreen" covers the page (used for the mobile menu). */
  variant?: 'sheet' | 'fullscreen';
}

/**
 * Modal built on the native <dialog> element, which traps focus, closes on Escape and
 * returns focus to the button that opened it.
 */
export function Dialog({ open, onClose, title, children, variant = 'sheet' }: DialogProps) {
  const ref = useRef<HTMLDialogElement>(null);
  const openRef = useRef(open);
  const titleId = useId();

  useEffect(() => {
    openRef.current = open;
    const dialog = ref.current;
    if (!dialog) return;
    if (open && !dialog.open) {
      if (typeof dialog.showModal === 'function') dialog.showModal();
      else dialog.setAttribute('open', '');
    } else if (!open && dialog.open) {
      if (typeof dialog.close === 'function') dialog.close();
      else dialog.removeAttribute('open');
    }
  }, [open]);

  // The native "close" event also fires when this component closes the dialog because
  // `open` became false (for example when a menu opens another dialog). Only report
  // closes the user started: Escape or the close button.
  const handleClose = () => {
    if (openRef.current) onClose();
  };

  return (
    <dialog ref={ref} className={`dialog dialog--${variant}`} aria-labelledby={titleId} onClose={handleClose}>
      <div className="dialog__header">
        <h2 id={titleId} className="dialog__title">
          {title}
        </h2>
        <button type="button" className="icon-btn dialog__close" onClick={onClose} aria-label="Close">
          <span aria-hidden="true">✕</span>
        </button>
      </div>
      <div className="dialog__body">{open && children}</div>
    </dialog>
  );
}
