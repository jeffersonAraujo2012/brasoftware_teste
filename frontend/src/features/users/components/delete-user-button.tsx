"use client";

import { useFormStatus } from "react-dom";
import { buttonStyles } from "@/shared/components/button-styles";
import { deleteUserAction } from "../actions/delete-user.action";

type DeleteUserButtonProps = {
  userId: number;
  userName: string;
};

export function DeleteUserButton({ userId, userName }: DeleteUserButtonProps) {
  const deleteThisUser = deleteUserAction.bind(null, String(userId));

  return (
    <form
      action={deleteThisUser}
      onSubmit={(event) => {
        if (!window.confirm(`Excluir o usuário ${userName}? Esta ação não pode ser desfeita.`)) {
          event.preventDefault();
        }
      }}
    >
      <SubmitButton />
    </form>
  );
}

function SubmitButton() {
  const { pending } = useFormStatus();

  return (
    <button type="submit" disabled={pending} className={buttonStyles.danger}>
      {pending ? "Excluindo..." : "Excluir"}
    </button>
  );
}
