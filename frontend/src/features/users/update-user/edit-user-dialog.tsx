"use client";

import type { Profile } from "@/shared/auth/profiles";
import { buttonStyles } from "@/shared/components/button-styles";
import { FormDialog } from "@/shared/components/form-dialog";
import { updateUserAction } from "./update-user.action";
import { initialFormState } from "../shared/user-form/user-form.state";
import { UserForm } from "../shared/user-form/user-form";
import type { User } from "../shared/user.types";

type EditUserDialogProps = {
  user: User;
  // Profiles the signed-in person may assign; the page reads them from the session.
  profiles: readonly Profile[];
  // "link" fits a table row; "button" fits a page header, next to other buttons.
  triggerStyle?: "link" | "button";
};

// Edits a user without leaving the current page. The form starts from the user the page rendered,
// and the page reloads after saving, so the next opening already shows the new values.
export function EditUserDialog({ user, profiles, triggerStyle = "link" }: EditUserDialogProps) {
  const updateThisUser = updateUserAction.bind(null, String(user.id));

  return (
    <FormDialog
      title="Editar usuário"
      description={`Usuário #${user.id}`}
      triggerLabel="Editar"
      triggerAriaLabel={`Editar ${user.fullName}`}
      triggerClassName={triggerStyle === "link" ? buttonStyles.link : buttonStyles.secondary}
    >
      {(close) => (
        <UserForm
          action={updateThisUser}
          initialState={initialFormState(user)}
          submitLabel="Salvar alterações"
          cancel={{ onCancel: close }}
          onSaved={close}
          profiles={profiles}
          framed={false}
          autoFocus
        />
      )}
    </FormDialog>
  );
}
