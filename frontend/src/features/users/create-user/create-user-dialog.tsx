"use client";

import { useCallback, useId, useRef, useState } from "react";
import { buttonStyles } from "@/shared/components/button-styles";
import { createUserAction } from "./create-user.action";
import { initialFormState } from "../shared/user-form/user-form.state";
import { UserForm } from "../shared/user-form/user-form";

type CreateUserDialogProps = {
  triggerLabel?: string;
  triggerStyle?: "button" | "link";
};

// Uses the native <dialog>: showModal() traps focus, makes the page behind it inert and closes on Esc.
export function CreateUserDialog({ triggerLabel = "Novo usuário", triggerStyle = "button" }: CreateUserDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  // A new key on every opening remounts the form, so it never shows values or errors from a previous attempt.
  const [formKey, setFormKey] = useState(0);

  const open = () => {
    setFormKey((key) => key + 1);
    dialogRef.current?.showModal();
  };

  const close = useCallback(() => dialogRef.current?.close(), []);

  return (
    <>
      <button
        type="button"
        onClick={open}
        className={
          triggerStyle === "button" ? buttonStyles.primary : "font-medium text-indigo-600 hover:text-indigo-500"
        }
      >
        {triggerLabel}
      </button>

      <dialog
        ref={dialogRef}
        aria-labelledby={titleId}
        onClick={(event) => {
          // A click on the dialog element itself is a click on the backdrop around the panel.
          if (event.target === event.currentTarget) {
            close();
          }
        }}
        className="m-auto w-full max-w-lg rounded-lg bg-white p-0 text-left shadow-xl backdrop:bg-slate-900/50"
      >
        <div className="p-6">
          <div className="mb-5 flex items-start justify-between">
            <div>
              <h2 id={titleId} className="text-lg font-semibold text-slate-900">
                Novo usuário
              </h2>
              <p className="mt-1 text-sm text-slate-600">A data de cadastro é registrada automaticamente.</p>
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

          <UserForm
            key={formKey}
            action={createUserAction}
            initialState={initialFormState()}
            submitLabel="Cadastrar"
            cancel={{ onCancel: close }}
            onSaved={close}
            framed={false}
            autoFocus
          />
        </div>
      </dialog>
    </>
  );
}
