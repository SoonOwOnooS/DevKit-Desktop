'use strict'
function main(args){return args.join(' ')||'项目已就绪'}
if(require.main===module) console.log(main(process.argv.slice(2)))
module.exports=main
