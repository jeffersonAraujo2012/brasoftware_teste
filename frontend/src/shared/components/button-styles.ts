const base =
  "inline-flex items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium transition-colors " +
  "focus-visible:outline-2 focus-visible:outline-offset-2 disabled:cursor-not-allowed disabled:opacity-60";

export const buttonStyles = {
  primary: `${base} bg-indigo-600 text-white hover:bg-indigo-500 focus-visible:outline-indigo-600`,
  secondary: `${base} border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 focus-visible:outline-slate-400`,
  danger: `${base} bg-red-600 text-white hover:bg-red-500 focus-visible:outline-red-600`,
  // An action that reads as a text link, such as the ones in table rows.
  link: "font-medium text-indigo-600 hover:text-indigo-500",
} as const;
