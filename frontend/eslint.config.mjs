import { defineConfig, globalIgnores } from "eslint/config";
import nextVitals from "eslint-config-next/core-web-vitals";
import nextTs from "eslint-config-next/typescript";

// Each feature is used only through its index.ts; its internal files can change freely.
const featureIndexOnly = {
  group: ["@/features/*/*"],
  message: "Import the feature through its public index, e.g. '@/features/users'.",
};

// Inside a feature, each use-case folder depends only on itself and on the feature's shared/ folder.
// Screens that combine use cases are composed by the routes in src/app.
const useCaseIsolation = {
  group: ["../*", "!../shared", "!../shared/**"],
  message: "A use case imports only its own files and '../shared'. Compose use cases in the route page.",
};

const eslintConfig = defineConfig([
  ...nextVitals,
  ...nextTs,
  {
    rules: {
      "no-restricted-imports": ["error", { patterns: [featureIndexOnly] }],
    },
  },
  {
    files: ["src/features/*/*/**"],
    ignores: ["src/features/*/shared/**"],
    rules: {
      "no-restricted-imports": ["error", { patterns: [featureIndexOnly, useCaseIsolation] }],
    },
  },
  // Override default ignores of eslint-config-next.
  globalIgnores([
    // Default ignores of eslint-config-next:
    ".next/**",
    "out/**",
    "build/**",
    "next-env.d.ts",
  ]),
]);

export default eslintConfig;
