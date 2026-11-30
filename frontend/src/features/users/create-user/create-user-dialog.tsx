"use client";

import type { Profile } from "@/shared/auth/profiles";
import { buttonStyles } from "@/shared/components/button-styles";
import { FormDialog } from "@/shared/components/form-dialog";
import { createUserAction } from "./create-user.action";
import { initialFormState } from "../shared/user-form/user-form.state";
import { UserForm } from "../shared/user-form/user-form";

type CreateUserDialogProps = {
  // Profiles the signed-in person may assign; the page reads them from the session.
  profiles: readonly Profile[];
  triggerLabel?: string;
  triggerStyle?: "button" | "link";
};

export function CreateUserDialog({ profiles, triggerLabel = "Novo usuário", triggerStyle = "button" }: CreateUserDialogProps) {
  return (
    <FormDialog
      title="Novo usuário"
      description="A data de cadastro é registrada automaticamente, e a conta de login é criada junto."
      triggerLabel={triggerLabel}
      triggerClassName={triggerStyle === "button" ? buttonStyles.primary : buttonStyles.link}
    >
      {(close) => (
        <UserForm
          action={createUserAction}
          initialState={initialFormState(undefined, profiles.at(-1))}
          submitLabel="Cadastrar"
          cancel={{ onCancel: close }}
          onSaved={close}
          profiles={profiles}
          askPassword
          framed={false}
          autoFocus
        />
      )}
    </FormDialog>
  );
}
