-- V2：原素瓶只剩一瓶时，在原说明后追加提醒；其它情况原样返回。
-- 整段被 DoString 执行，C# 会取第一个返回值当 describe 函数。
return function(itemId, count, description)
    -- 只对"原素瓶 + 仅剩一瓶"追加提示
    if itemId == "estus_flask_test" and count == 1 then
        -- ".." 拼接字符串；"\n" 换行，让提醒另起一行
        return description .. "\n仅剩一瓶"
    end
    -- 其它情况原样返回，保证 C# 永远收到合法字符串
    return description
end