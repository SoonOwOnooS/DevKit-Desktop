const assert = require('node:assert/strict')
assert.equal(require('./index.cjs')(['a','b']),'a b')
console.log('PASS')
