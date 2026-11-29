import { PageHeader } from "@/shared/components/page-header";
import { updateUserAction } from "../actions/update-user.action";
import { initialFormState } from "../actions/form-state";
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
