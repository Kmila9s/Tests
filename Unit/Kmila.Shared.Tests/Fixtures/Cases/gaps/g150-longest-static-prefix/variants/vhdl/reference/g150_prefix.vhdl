-- G150 step 2: the driver of r.data(i) is its longest static prefix, r.data (LRM 14.7.2); r.valid has its own driver.
library ieee;
use ieee.std_logic_1164.all;

entity g150_prefix is
end entity;

architecture sim of g150_prefix is
  type rec_t is record
    data  : std_logic_vector(3 downto 0);
    valid : std_logic;
  end record;
  signal r : rec_t := (data => "0000", valid => '0');
  signal i : integer range 0 to 3 := 0;
  signal data_o  : std_logic_vector(3 downto 0);
  signal valid_o : std_logic;
begin
  data_o  <= r.data;   -- observers: GHDL does not dump a record
  valid_o <= r.valid;

  writer : process
  begin
    for k in 0 to 3 loop
      i <= k;
      wait for 1 ns;
      r.data(i) <= '1';
      wait for 1 ns;
    end loop;
    wait;
  end process;

  flag : process
  begin
    wait for 3 ns;
    r.valid <= '1';
    wait for 4 ns;
    r.valid <= '0';
    wait;
  end process;
end architecture;
