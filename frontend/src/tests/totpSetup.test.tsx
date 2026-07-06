import { describe, it } from "vitest";

// skipped until we have an MSW harness, authService now does real fetches
describe.skip("TOTP registration setup (needs fetch mock)", () => {
  it("supports six-digit entry and continues after verification", () => {});
  it("supports paste and shows a generic invalid-code error", () => {});
});
