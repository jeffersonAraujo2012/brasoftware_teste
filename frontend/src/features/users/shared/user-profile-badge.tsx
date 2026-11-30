import { PROFILE_LABELS, type Profile } from "@/shared/auth/profiles";

const PROFILE_STYLES: Record<Profile, string> = {
  master: "bg-violet-50 text-violet-700 ring-violet-600/20",
  manager: "bg-indigo-50 text-indigo-700 ring-indigo-600/20",
  buyer: "bg-amber-50 text-amber-700 ring-amber-600/20",
  seller: "bg-sky-50 text-sky-700 ring-sky-600/20",
};

export function UserProfileBadge({ profile }: { profile: Profile }) {
  return (
    <span className={`inline-flex rounded-full px-2 py-0.5 text-xs font-medium ring-1 ring-inset ${PROFILE_STYLES[profile]}`}>
      {PROFILE_LABELS[profile]}
    </span>
  );
}
