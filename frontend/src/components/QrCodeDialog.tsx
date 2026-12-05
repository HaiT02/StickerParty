import { useEffect, useState } from 'react';
import { Dialog } from './Dialog';

interface QrCodeDialogProps {
  open: boolean;
  onClose: () => void;
  code: string;
  link: string;
}

/** Shows the invite link as a QR code so friends in the same room can join with their phones. */
export function QrCodeDialog({ open, onClose, code, link }: QrCodeDialogProps) {
  const [image, setImage] = useState<string | null>(null);

  useEffect(() => {
    if (!open) return;
    let cancelled = false;
    // Loaded on demand so the QR library is not part of the first page load.
    void import('qrcode')
      .then((qr) =>
        qr.toDataURL(link, { margin: 1, width: 320, color: { dark: '#2b2b2b', light: '#fffdf7' } }),
      )
      .then((url) => !cancelled && setImage(url))
      .catch(() => !cancelled && setImage(null));
    return () => {
      cancelled = true;
    };
  }, [open, link]);

  return (
    <Dialog open={open} onClose={onClose} title="Scan to join">
      <div className="qr">
        {image ? (
          <img className="qr__image" src={image} alt={`QR code for the invite link to room ${code}`} />
        ) : (
          <p className="muted">Making the QR code…</p>
        )}
        <p>
          Room code <strong className="qr__code">{code}</strong>
        </p>
        <p className="muted small qr__link">{link}</p>
      </div>
    </Dialog>
  );
}
