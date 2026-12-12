-- V2 给只剩一瓶的背包格子追加提醒；其他数量仍显示原说明。
return function(itemId, count, description)
    if itemId == "estus_flask_test" and count == 1 then
        return description .. "\n仅剩一瓶"
    end
    return description
end
