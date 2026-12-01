/** One linked user's my.microting.com sign-in status, from GET api/identity/central-status. */
export interface CentralLoginStatusModel {
  tenantUserId: number;
  accountId: string | null;
  lastLoginAt: string | null;
  twoFactorEnabled: boolean;
  locked: boolean;
  /** "password" | "google" | "microsoft" | "facebook" | "apple" | "sms"; empty until first set up. */
  methods: string[];
}
