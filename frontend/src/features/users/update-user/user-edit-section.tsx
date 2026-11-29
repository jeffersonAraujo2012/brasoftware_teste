import { PageHeader } from "@/shared/components/page-header";
import { updateUserAction } from "./update-user.action";
import { initialFormState } from "../shared/user-form/user-form.state";
import { loadUserOrNotFound } from "../shared/user.api";
import { UserForm } from "../shared/user-form/user-form";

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
