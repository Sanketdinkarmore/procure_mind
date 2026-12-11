export type ApprovalRuleStep = {
  id: string
  stepNumber: number
  requiredRole: string
  maximumApproverAmount: number | null
}

export type ApprovalRule = {
  id: string
  name: string
  minimumAmount: number
  maximumAmount: number | null
  currencyCode: string
  isActive: boolean
  priority: number
  steps: ApprovalRuleStep[]
}

export type ApprovalRuleStepInput = {
  stepNumber: number
  requiredRole: string
  maximumApproverAmount: number | null
}

export type ApprovalRuleInput = {
  name: string
  minimumAmount: number
  maximumAmount: number | null
  currencyCode: string
  isActive: boolean
  priority: number
  steps: ApprovalRuleStepInput[]
}
