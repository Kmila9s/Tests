-- G148: a line variable local to a procedure starts empty (null) at every call.
use std.textio.all;

entity line_per_call is
end entity line_per_call;

architecture sim of line_per_call is
  procedure emit(n : integer) is
    variable l : line;
  begin
    write(l, string'("n="));
    write(l, n);
    if n = 2 then
      writeline(output, l);
    end if;
  end procedure emit;
begin
  p : process
  begin
    emit(1);
    emit(2);
    wait;
  end process p;
end architecture sim;
