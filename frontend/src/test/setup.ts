import '@testing-library/jest-dom/vitest'
import { configure } from '@testing-library/react'

// The first render of a file can take over the default 1 s on a busy machine or CI runner.
configure({ asyncUtilTimeout: 5000 })
