export type ApprovalDelegation = {
  id: string
  delegatorUserId: string
  delegatorName: string
  delegateUserId: string
  delegateName: string
  role: string | null
  startsOn: string
  endsOn: string
  isActive: boolean
  isCurrentlyEffective: boolean
  reason: string | null
  createdAtUtc: string
}

export type DelegationCandidate = {
  id: string
  name: string
  email: string
  roles: string[]
}
