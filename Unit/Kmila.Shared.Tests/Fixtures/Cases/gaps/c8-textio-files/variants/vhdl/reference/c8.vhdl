-- C8/C9/C10: textio on files the design writes (write_mode), writeline to its own file,
-- file_open/file_close, and hread/oread/owrite/bwrite; the values read back drive signals.
library ieee;
use ieee.std_logic_1164.all;
use std.textio.all;

entity c8 is
end entity;

architecture sim of c8 is
  signal h  : std_logic_vector(7 downto 0);
  signal o  : std_logic_vector(5 downto 0);
  signal b  : std_logic_vector(3 downto 0);
  signal n  : integer := 0;
  signal ok : boolean := false;
begin
  process
    file f : text open write_mode is "c8_out.txt";
    variable l : line;
    variable vh : std_logic_vector(7 downto 0);
    variable vo : std_logic_vector(5 downto 0);
    variable vb : std_logic_vector(3 downto 0);
    variable vn : integer;
    variable st : file_open_status;
  begin
    hwrite(l, std_logic_vector'(x"A7"));
    writeline(f, l);
    owrite(l, std_logic_vector'("101011"));
    writeline(f, l);
    bwrite(l, std_logic_vector'("0110"));
    write(l, string'(" "));
    write(l, 42);
    writeline(f, l);
    file_close(f);
    file_open(st, f, "c8_out.txt", read_mode);
    ok <= st = open_ok;
    readline(f, l);
    hread(l, vh);
    readline(f, l);
    oread(l, vo);
    readline(f, l);
    read(l, vb);
    read(l, vn);
    file_close(f);
    wait for 1 ns;
    h <= vh;
    o <= vo;
    b <= vb;
    n <= vn;
    wait;
  end process;
end architecture;
