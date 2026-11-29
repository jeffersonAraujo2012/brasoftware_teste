"use client";

import { useCallback, useId, useState, type ReactNode } from "react";

type FormDialogProps = {
  title: string;
  description?: string;
  triggerLabel: string;
  triggerClassName: string;
  // Accessible name of the trigger when its visible label repeats, such as an "Editar" on every table row.
  triggerAriaLabel?: string;
  // Receives the function that closes the dialog, for the form's cancel button and for after saving.
  children: (close: () => void) => ReactNode;
};

// Uses the native <dialog>: showModal() traps focus, makes the page behind it inert and closes on Esc.
export function FormDialog({
  title,
  description,
  triggerLabel,
  triggerClassName,
  triggerAriaLabel,
  children,
}: FormDialogProps) {
  // Kept in state through a callback ref, so the close function handed to the content is a render-safe value.
  const [dialog, setDialog] = useState<HTMLDialogElement | null>(null);
  const titleId = useId();
  // A new key on every opening remounts the content, so it never shows values or errors from a previous attempt.
  const [contentKey, setContentKey] = useState(0);

  const open = () => {
    setContentKey((key) => key + 1);
    dialog?.showModal();
  };

  const close = useCallback(() => dialog?.close(), [dialog]);

  return (
    <>
      <button type="button" onClick={open} aria-label={triggerAriaLabel} className={triggerClassName}>
        {triggerLabel}
      </button>

      <dialog
        ref={setDialog}
        aria-labelledby={titleId}
        onClick={(event) => {
          // A click on the dialog element itself is a click on the backdrop around the panel.
          if (event.target === event.currentTarget) {
            close();
          }
        }}
        // The dialog can sit inside a table cell, so it resets the alignment and wrapping it would inherit.
        className="m-auto w-full max-w-lg rounded-lg bg-white p-0 text-left font-normal whitespace-normal shadow-xl backdrop:bg-slate-900/50"
      >
        <div className="p-6">
          <div className="mb-5 flex items-start justify-between">
            <div>
              <h2 id={titleId} className="text-lg font-semibold text-slate-900">
                {title}
              </h2>
              {description && <p className="mt-1 text-sm text-slate-600">{description}</p>}
            </div>
            <button
              type="button"
              onClick={close}
              aria-label="Fechar"
              className="rounded-md p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-600"
            >
              <span aria-hidden="true">✕</span>
            </button>
          </div>

          <div key={contentKey}>{children(close)}</div>
        </div>
      </dialog>
    </>
  );
}
