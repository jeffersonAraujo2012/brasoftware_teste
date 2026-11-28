import { PageHeader } from "@/shared/components/page-header";
import { updateUserAction } from "../actions/user-actions";
import { initialFormState } from "../actions/user-form-state";
import { loadUserOrNotFound } from "../api/load-user";
import { UserForm } from "./user-form";

type UserEditSectionProps = {
  params: Promise<{ id: string }>;
};

export async function UserEditSection({ params }: UserEditSectionProps) {
  const { id } = await params;
  const user = await loadUserOrNotFound(id);
  const updateThisUser = updateUserAction.bind(null, String(user.id));

  return (
    <>
      <PageHeader title="Editar usuário" description={user.fullName} />
      <UserForm
        action={updateThisUser}
        initialState={initialFormState(user)}
        submitLabel="Salvar alterações"
        cancel={{ href: `/users/${user.id}` }}
      />
    </>
  );
}
