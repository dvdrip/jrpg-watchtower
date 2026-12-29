import { useEffect, useId, useRef, type ReactNode } from 'react';
import { focusPageTitle } from '../lib/focus.ts';

interface DialogProps {
  title: string;
  busy: boolean;
  onClose: () => void;
  children: ReactNode;
}

export function Dialog({ title, busy, onClose, children }: DialogProps) {
  const titleId = useId();
  const dialogRef = useRef<HTMLDialogElement>(null);
  const openerRef = useRef<Element | null>(null);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (dialog && !dialog.open) {
      openerRef.current = document.activeElement;
      dialog.showModal();
    }
    return () => {
      const opener = openerRef.current;
      // The opener is gone if its row was removed.
      if (opener instanceof HTMLElement && opener.isConnected) opener.focus();
      else focusPageTitle();
    };
  }, []);

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={titleId}
      onCancel={(event) => {
        event.preventDefault();
        if (!busy) onClose();
      }}
      onClose={onClose}
    >
      <h2 id={titleId}>{title}</h2>
      {children}
    </dialog>
  );
}
