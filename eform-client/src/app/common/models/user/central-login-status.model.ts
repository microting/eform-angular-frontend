/** One linked user's my.microting.com sign-in status, from GET api/identity/central-status. */
export interface CentralLoginStatusModel {
  tenantUserId: number;
  accountId: string | null;
  lastLoginAt: string | null;
  twoFactorEnabled: boolean;
  locked: boolean;
  /** "password" | "google" | "microsoft" | "facebook" | "apple" | "sms"; empty until first set up. */
  methods: string[];
  /** The central copy's address and whether it is confirmed there. */
  email: string | null;
  emailConfirmed: boolean;
  /** The central copy's number (E.164) and whether it is confirmed there. */
  phone: string | null;
  phoneConfirmed: boolean;
}
