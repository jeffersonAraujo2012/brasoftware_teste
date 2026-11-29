"use client";

import { buttonStyles } from "@/shared/components/button-styles";
import { FormDialog } from "@/shared/components/form-dialog";
import { createUserAction } from "./create-user.action";
import { initialFormState } from "../shared/user-form/user-form.state";
import { UserForm } from "../shared/user-form/user-form";

type CreateUserDialogProps = {
  triggerLabel?: string;
  triggerStyle?: "button" | "link";
};

export function CreateUserDialog({ triggerLabel = "Novo usuário", triggerStyle = "button" }: CreateUserDialogProps) {
  return (
    <FormDialog
      title="Novo usuário"
      description="A data de cadastro é registrada automaticamente."
      triggerLabel={triggerLabel}
      triggerClassName={triggerStyle === "button" ? buttonStyles.primary : buttonStyles.link}
    >
      {(close) => (
        <UserForm
          action={createUserAction}
          initialState={initialFormState()}
          submitLabel="Cadastrar"
          cancel={{ onCancel: close }}
          onSaved={close}
          framed={false}
          autoFocus
        />
      )}
    </FormDialog>
  );
}
