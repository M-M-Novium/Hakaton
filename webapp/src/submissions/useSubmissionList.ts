import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useEffectEvent, useState } from 'react'
import { useAuth } from '@/auth'
import { useConnectionStatus, useDeskEvent } from '@/realtime'
import { addToList, forgetSubmission, submissionKeys } from './submission-queries'
import type { SubmissionList } from './submission-types'

/**
 * The desk's waiting submissions. The server list is the source of truth (contracts/realtime-events.md): it is
 * loaded on open and after every (re)connect; live events update it at once and then trigger a reload.
 */
export function useSubmissionList() {
  const { api } = useAuth()
  const queryClient = useQueryClient()
  const [newIds, setNewIds] = useState<ReadonlySet<string>>(() => new Set())
  const [announcement, setAnnouncement] = useState('')

  const query = useQuery({
    queryKey: submissionKeys.list,
    queryFn: () => api.request<SubmissionList>('/api/submissions'),
  })

  useDeskEvent('SubmissionReceived', (item) => {
    addToList(queryClient, item)
    setNewIds((current) => new Set(current).add(item.submission_id))
    setAnnouncement(`Stigao je nov podnesak: ${item.process.name}.`)
    void queryClient.invalidateQueries({ queryKey: submissionKeys.list })
  })

  useDeskEvent('SubmissionRemoved', ({ submission_id: submissionId }) => {
    forgetSubmission(queryClient, submissionId)
    void queryClient.invalidateQueries({ queryKey: submissionKeys.list })
  })

  useReloadOnConnect(() => void queryClient.invalidateQueries({ queryKey: submissionKeys.list }))

  function markSeen(submissionId: string) {
    setNewIds((current) => {
      if (!current.has(submissionId)) return current
      const next = new Set(current)
      next.delete(submissionId)
      return next
    })
  }

  return { query, newIds, markSeen, announcement }
}

/**
 * Calls `reload` every time the live channel becomes connected — the first time too, because a submission can
 * arrive between loading the list and the channel opening, and events missed during an outage are never resent.
 */
function useReloadOnConnect(reload: () => void) {
  const status = useConnectionStatus()
  const handleConnected = useEffectEvent(reload)

  useEffect(() => {
    if (status === 'connected') handleConnected()
  }, [status])
}
